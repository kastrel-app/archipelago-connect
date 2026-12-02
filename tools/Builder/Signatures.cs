// Shared by the builder and the tests (tests/Tests.csproj links this file).
#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Kastrel.Connect.Build;

/// <summary>
/// The types of a set of assemblies with every member written out in full, the way the stand-in
/// check compares them: "method static System.Void SetConnectionInfo(System.String url, System.Int32 port)".
/// Reads metadata only, so the game's and Unity's assemblies need not be there.
/// </summary>
sealed class Signatures
{
    public sealed record TypeInfo(string Name, string? Base, bool FromGame, List<string> Members);

    public readonly Dictionary<string, TypeInfo> Types = new();

    /// <summary>The types of <paramref name="dlls"/>; with <paramref name="publicOnly"/> only what other assemblies can use.</summary>
    public static Signatures Read(IEnumerable<string> dlls, bool publicOnly = false)
    {
        var s = new Signatures();
        foreach (var dll in dlls)
        {
            try
            {
                using var stream = File.OpenRead(dll);
                using var pe = new PEReader(stream);
                if (!pe.HasMetadata) continue;
                s.Add(pe.GetMetadataReader(), publicOnly);
            }
            catch (BadImageFormatException)
            {
                // not a .NET assembly
            }
        }
        return s;
    }

    static bool IsPublic(TypeAttributes a) => (a & TypeAttributes.VisibilityMask) is TypeAttributes.Public or TypeAttributes.NestedPublic;

    public static Signatures ReadDir(string dir) => Read(Directory.EnumerateFiles(dir, "*.dll", SearchOption.AllDirectories));

    void Add(MetadataReader md, bool publicOnly)
    {
        var names = new Names(md);
        foreach (var h in md.TypeDefinitions)
        {
            var t = md.GetTypeDefinition(h);
            var name = names.Of(h);
            if (name.Contains('<')) continue; // <Module> and what the compiler makes for lambdas
            if (publicOnly && !IsPublic(t.Attributes)) continue;
            var members = new List<string>();
            foreach (var mh in t.GetMethods())
            {
                var m = md.GetMethodDefinition(mh);
                var methodName = md.GetString(m.Name);
                if (publicOnly && (m.Attributes & MethodAttributes.MemberAccessMask) != MethodAttributes.Public) continue;
                // accessors are listed as the property or event they belong to
                if ((m.Attributes & MethodAttributes.SpecialName) != 0 && methodName != ".ctor" && methodName != ".cctor") continue;
                if (methodName == ".cctor") continue;
                var sig = m.DecodeSignature(names, null);
                var parameters = new string[sig.ParameterTypes.Length];
                foreach (var ph in m.GetParameters())
                {
                    var p = md.GetParameter(ph);
                    if (p.SequenceNumber > 0 && p.SequenceNumber <= parameters.Length) parameters[p.SequenceNumber - 1] = md.GetString(p.Name);
                }
                var list = sig.ParameterTypes.Select((pt, i) => pt + " " + (parameters[i] ?? "")).ToList();
                var isStatic = (m.Attributes & MethodAttributes.Static) != 0;
                members.Add($"method {(isStatic ? "static " : "")}{sig.ReturnType} {methodName}({string.Join(", ", list)})");
            }
            foreach (var fh in t.GetFields())
            {
                var f = md.GetFieldDefinition(fh);
                var fieldName = md.GetString(f.Name);
                if (publicOnly && (f.Attributes & FieldAttributes.FieldAccessMask) != FieldAttributes.Public) continue;
                if (fieldName.Contains('<')) continue; // compiler-made backing fields
                var isStatic = (f.Attributes & FieldAttributes.Static) != 0;
                members.Add($"field {(isStatic ? "static " : "")}{f.DecodeSignature(names, null)} {fieldName}");
            }
            foreach (var ph in t.GetProperties())
            {
                var p = md.GetPropertyDefinition(ph);
                var sig = p.DecodeSignature(names, null);
                var accessors = p.GetAccessors();
                var accessor = !accessors.Getter.IsNil ? accessors.Getter : accessors.Setter;
                if (publicOnly && !new[] { accessors.Getter, accessors.Setter }.Any(a => !a.IsNil && (md.GetMethodDefinition(a).Attributes & MethodAttributes.MemberAccessMask) == MethodAttributes.Public)) continue;
                var isStatic = !accessor.IsNil && (md.GetMethodDefinition(accessor).Attributes & MethodAttributes.Static) != 0;
                members.Add($"property {(isStatic ? "static " : "")}{sig.ReturnType} {md.GetString(p.Name)}");
            }
            foreach (var eh in t.GetEvents())
            {
                var e = md.GetEventDefinition(eh);
                members.Add($"event {names.OfHandle(e.Type)} {md.GetString(e.Name)}");
            }
            var fromGame = t.GetCustomAttributes().Any(a => names.AttributeName(md.GetCustomAttribute(a)) == "FromGameAttribute");
            Types.TryAdd(name, new TypeInfo(name, t.BaseType.IsNil ? null : names.OfHandle(t.BaseType), fromGame, members));
        }
    }

    /// <summary>Whether <paramref name="type"/> or one of its base types (as far as they are known) has <paramref name="member"/>.</summary>
    public bool Has(string type, string member)
    {
        for (string? cur = type; cur != null && Types.TryGetValue(cur, out var info); cur = info.Base)
            if (info.Members.Contains(member)) return true;
        return false;
    }

    /// <summary>Whether a member of that name exists on the type or its known base types, whatever its signature.</summary>
    public bool HasName(string type, string name)
    {
        for (string? cur = type; cur != null && Types.TryGetValue(cur, out var info); cur = info.Base)
            if (info.Members.Any(m => MemberName(m) == name)) return true;
        return false;
    }

    public static string MemberName(string member)
    {
        var head = member.Contains('(') ? member[..member.IndexOf('(')] : member;
        return head[(head.LastIndexOf(' ') + 1)..];
    }

    /// <summary>The tests' own types and this check; everything else in the tests' assembly stands in for a mod or the game.</summary>
    static readonly string[] OwnNamespaces = { "Kastrel.Connect.Tests.", "Kastrel.Connect.Build." };

    public static bool IsStandIn(TypeInfo t) => !OwnNamespaces.Any(ns => t.Name.StartsWith(ns, StringComparison.Ordinal));

    /// <summary>
    /// Where the stand-ins of <paramref name="mod"/>'s types differ from the real ones: another base
    /// type, or a member the mod does not have exactly so (name, static or not, types, parameter
    /// names; Harmony binds patch parameters by name). Stand-ins may leave out what the adapters
    /// do not use. Types marked [FromGame] and types the mod does not have are not looked at here.
    /// </summary>
    public static List<string> Mismatches(Signatures standIns, Signatures mod)
    {
        var problems = new List<string>();
        foreach (var s in standIns.Types.Values.Where(IsStandIn).OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            if (s.FromGame || !mod.Types.TryGetValue(s.Name, out var real)) continue;
            if (s.Base != real.Base) problems.Add($"{s.Name} derives from {real.Base} in the mod, the stand-in from {s.Base}");
            foreach (var m in s.Members)
            {
                // the compiler gives every class without constructors this one
                if (m == "method System.Void .ctor()") continue;
                if (mod.Has(s.Name, m)) continue;
                var name = MemberName(m);
                var near = mod.Types.TryGetValue(s.Name, out var t) ? t.Members.Where(x => MemberName(x) == name).ToList() : new List<string>();
                problems.Add($"{s.Name}: the mod has no {m}" + (near.Count == 0 ? "" : "; it has " + string.Join(" / ", near)));
            }
        }
        return problems;
    }

    /// <summary>Type names as C# would write them in full, for signatures and base types.</summary>
    sealed class Names(MetadataReader md) : ISignatureTypeProvider<string, object?>
    {
        public string Of(TypeDefinitionHandle h)
        {
            var t = md.GetTypeDefinition(h);
            var name = md.GetString(t.Name);
            if (t.IsNested) return Of(t.GetDeclaringType()) + "+" + name;
            var ns = md.GetString(t.Namespace);
            return ns.Length == 0 ? name : ns + "." + name;
        }

        public string Of(TypeReferenceHandle h)
        {
            var t = md.GetTypeReference(h);
            var name = md.GetString(t.Name);
            if (t.ResolutionScope.Kind == HandleKind.TypeReference) return Of((TypeReferenceHandle)t.ResolutionScope) + "+" + name;
            var ns = md.GetString(t.Namespace);
            return ns.Length == 0 ? name : ns + "." + name;
        }

        public string OfHandle(EntityHandle h) => h.Kind switch
        {
            HandleKind.TypeDefinition => Of((TypeDefinitionHandle)h),
            HandleKind.TypeReference => Of((TypeReferenceHandle)h),
            HandleKind.TypeSpecification => md.GetTypeSpecification((TypeSpecificationHandle)h).DecodeSignature(this, null),
            _ => "?",
        };

        public string AttributeName(CustomAttribute a)
        {
            switch (a.Constructor.Kind)
            {
                case HandleKind.MethodDefinition:
                    return md.GetString(md.GetTypeDefinition(md.GetMethodDefinition((MethodDefinitionHandle)a.Constructor).GetDeclaringType()).Name);
                case HandleKind.MemberReference:
                    var parent = md.GetMemberReference((MemberReferenceHandle)a.Constructor).Parent;
                    var full = OfHandle(parent);
                    return full[(full.LastIndexOfAny(new[] { '.', '+' }) + 1)..];
                default:
                    return "";
            }
        }

        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => "System." + typeCode;
        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => Of(handle);
        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => Of(handle);
        public string GetTypeFromSpecification(MetadataReader reader, object? context, TypeSpecificationHandle handle, byte rawTypeKind) =>
            reader.GetTypeSpecification(handle).DecodeSignature(this, context);
        public string GetSZArrayType(string elementType) => elementType + "[]";
        public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[" + new string(',', shape.Rank - 1) + "]";
        public string GetByReferenceType(string elementType) => elementType + "&";
        public string GetPointerType(string elementType) => elementType + "*";
        public string GetPinnedType(string elementType) => elementType;
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) =>
            genericType + "<" + string.Join(",", typeArguments) + ">";
        public string GetGenericTypeParameter(object? genericContext, int index) => "!" + index;
        public string GetGenericMethodParameter(object? genericContext, int index) => "!!" + index;
        public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr";
    }
}
