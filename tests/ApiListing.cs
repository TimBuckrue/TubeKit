// Lists the public API of an assembly, one line per type and member, sorted, from its metadata alone. Nothing of it is
// loaded or run, so it needs neither Unity nor the game. Runs on RETUBED's .NET:
//     dotnet ApiListing.dll <assembly.dll> [<out.txt>]
// tests\test_api.py compares the listing of TubeKit.dll with tests\api\TubeKit.api.txt.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;

static class ApiListing
{
    sealed class Ctx
    {
        public string[] TypeParams = new string[0];
        public string[] MethodParams = new string[0];
    }

    sealed class Provider : ISignatureTypeProvider<string, Ctx>
    {
        readonly MetadataReader md;
        public Provider(MetadataReader md) { this.md = md; }

        public string GetPrimitiveType(PrimitiveTypeCode t) => t switch
        {
            PrimitiveTypeCode.Boolean => "bool", PrimitiveTypeCode.Byte => "byte", PrimitiveTypeCode.Char => "char",
            PrimitiveTypeCode.Double => "double", PrimitiveTypeCode.Int16 => "short", PrimitiveTypeCode.Int32 => "int",
            PrimitiveTypeCode.Int64 => "long", PrimitiveTypeCode.Object => "object", PrimitiveTypeCode.SByte => "sbyte",
            PrimitiveTypeCode.Single => "float", PrimitiveTypeCode.String => "string", PrimitiveTypeCode.UInt16 => "ushort",
            PrimitiveTypeCode.UInt32 => "uint", PrimitiveTypeCode.UInt64 => "ulong", PrimitiveTypeCode.Void => "void",
            PrimitiveTypeCode.IntPtr => "nint", PrimitiveTypeCode.UIntPtr => "nuint", PrimitiveTypeCode.TypedReference => "typedref",
            _ => t.ToString(),
        };

        public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte kind) => FullName(r, h);
        public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte kind) => RefName(r, h);
        public string GetTypeFromSpecification(MetadataReader r, Ctx c, TypeSpecificationHandle h, byte kind) => r.GetTypeSpecification(h).DecodeSignature(this, c);
        public string GetSZArrayType(string e) => e + "[]";
        public string GetArrayType(string e, ArrayShape s) => e + "[" + new string(',', s.Rank - 1) + "]";
        public string GetByReferenceType(string e) => "ref " + e;
        public string GetPointerType(string e) => e + "*";
        public string GetPinnedType(string e) => e;
        public string GetModifiedType(string m, string u, bool req) => u;
        public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
        public string GetGenericTypeParameter(Ctx c, int i) => i < c.TypeParams.Length ? c.TypeParams[i] : "!" + i;
        public string GetGenericMethodParameter(Ctx c, int i) => i < c.MethodParams.Length ? c.MethodParams[i] : "!!" + i;

        public string GetGenericInstantiation(string g, ImmutableArray<string> args)
        {
            int tick = g.IndexOf('`');
            var name = tick >= 0 ? g.Substring(0, tick) : g;
            if (name == "System.Nullable" && args.Length == 1) return args[0] + "?";
            return name + "<" + string.Join(", ", args) + ">";
        }
    }

    static string FullName(MetadataReader r, TypeDefinitionHandle h)
    {
        var t = r.GetTypeDefinition(h);
        var name = r.GetString(t.Name);
        var decl = t.GetDeclaringType();
        if (!decl.IsNil) return FullName(r, decl) + "." + name;
        var ns = r.GetString(t.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    static string RefName(MetadataReader r, TypeReferenceHandle h)
    {
        var t = r.GetTypeReference(h);
        var name = r.GetString(t.Name);
        if (t.ResolutionScope.Kind == HandleKind.TypeReference) return RefName(r, (TypeReferenceHandle)t.ResolutionScope) + "." + name;
        var ns = r.GetString(t.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    static string Clean(string s)
    {
        // generic arity marks out of plain names: List`1 -> List
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '`') { while (i + 1 < s.Length && char.IsDigit(s[i + 1])) i++; continue; }
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    static bool TypeVisible(MetadataReader r, TypeDefinition t)
    {
        var v = t.Attributes & TypeAttributes.VisibilityMask;
        if (v == TypeAttributes.Public) return true;
        if (v == TypeAttributes.NestedPublic || v == TypeAttributes.NestedFamily || v == TypeAttributes.NestedFamORAssem)
            return TypeVisible(r, r.GetTypeDefinition(t.GetDeclaringType()));
        return false;
    }

    static string Access(MethodAttributes a)
    {
        switch (a & MethodAttributes.MemberAccessMask)
        {
            case MethodAttributes.Public: return "public";
            case MethodAttributes.Family: case MethodAttributes.FamORAssem: return "protected";
            default: return null;
        }
    }

    static string FieldAccess(FieldAttributes a)
    {
        switch (a & FieldAttributes.FieldAccessMask)
        {
            case FieldAttributes.Public: return "public";
            case FieldAttributes.Family: case FieldAttributes.FamORAssem: return "protected";
            default: return null;
        }
    }

    static string Constant(MetadataReader r, ConstantHandle h)
    {
        if (h.IsNil) return null;
        var c = r.GetConstant(h);
        var b = r.GetBlobReader(c.Value);
        switch (c.TypeCode)
        {
            case ConstantTypeCode.Boolean: return b.ReadBoolean() ? "true" : "false";
            case ConstantTypeCode.Char: return "'" + b.ReadChar() + "'";
            case ConstantTypeCode.SByte: return b.ReadSByte().ToString();
            case ConstantTypeCode.Byte: return b.ReadByte().ToString();
            case ConstantTypeCode.Int16: return b.ReadInt16().ToString();
            case ConstantTypeCode.UInt16: return b.ReadUInt16().ToString();
            case ConstantTypeCode.Int32: return b.ReadInt32().ToString();
            case ConstantTypeCode.UInt32: return b.ReadUInt32().ToString();
            case ConstantTypeCode.Int64: return b.ReadInt64().ToString();
            case ConstantTypeCode.UInt64: return b.ReadUInt64().ToString();
            case ConstantTypeCode.Single: return b.ReadSingle().ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            case ConstantTypeCode.Double: return b.ReadDouble().ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            case ConstantTypeCode.String: return "\"" + b.ReadUTF16(b.Length) + "\"";
            case ConstantTypeCode.NullReference: return "null";
            default: return "?";
        }
    }

    static string[] GenericNames(MetadataReader r, GenericParameterHandleCollection ps)
        => ps.Select(p => r.GetString(r.GetGenericParameter(p).Name)).ToArray();

    static string Method(MetadataReader r, Provider p, Ctx tctx, MethodDefinition m, string typeShort, out bool special)
    {
        var name = r.GetString(m.Name);
        var ctx = new Ctx { TypeParams = tctx.TypeParams, MethodParams = GenericNames(r, m.GetGenericParameters()) };
        var sig = m.DecodeSignature(p, ctx);
        var pars = m.GetParameters().Select(h => r.GetParameter(h)).Where(x => x.SequenceNumber > 0).OrderBy(x => x.SequenceNumber).ToList();
        var parts = new List<string>();
        for (int i = 0; i < sig.ParameterTypes.Length; i++)
        {
            var pr = i < pars.Count ? pars[i] : default;
            string pname = i < pars.Count ? r.GetString(pr.Name) : "p" + i;
            string def = i < pars.Count && (pr.Attributes & ParameterAttributes.HasDefault) != 0 ? " = " + (Constant(r, pr.GetDefaultValue()) ?? "default") : "";
            string mod = i < pars.Count && (pr.Attributes & ParameterAttributes.Out) != 0 && sig.ParameterTypes[i].StartsWith("ref ") ? "out " + sig.ParameterTypes[i].Substring(4) : sig.ParameterTypes[i];
            if (i < pars.Count && pr.GetCustomAttributes().Any(a => AttrName(r, r.GetCustomAttribute(a)) == "System.ParamArrayAttribute")) mod = "params " + mod;
            parts.Add(Clean(mod) + " " + pname + def);
        }
        string gen = ctx.MethodParams.Length > 0 ? "<" + string.Join(", ", ctx.MethodParams) + ">" : "";
        special = (m.Attributes & MethodAttributes.SpecialName) != 0;
        string stat = (m.Attributes & MethodAttributes.Static) != 0 ? "static " : "";
        string virt = (m.Attributes & MethodAttributes.Abstract) != 0 ? "abstract " : (m.Attributes & MethodAttributes.Virtual) != 0 && (m.Attributes & MethodAttributes.Final) == 0 ? "virtual " : "";
        if (name == ".ctor") return $"ctor {typeShort}({string.Join(", ", parts)})";
        if (name == ".cctor") return null;
        return $"method {stat}{virt}{Clean(sig.ReturnType)} {name}{gen}({string.Join(", ", parts)})";
    }

    static string AttrName(MetadataReader r, CustomAttribute a)
    {
        if (a.Constructor.Kind == HandleKind.MemberReference)
        {
            var mr = r.GetMemberReference((MemberReferenceHandle)a.Constructor);
            if (mr.Parent.Kind == HandleKind.TypeReference) return RefName(r, (TypeReferenceHandle)mr.Parent);
        }
        else if (a.Constructor.Kind == HandleKind.MethodDefinition)
            return FullName(r, r.GetMethodDefinition((MethodDefinitionHandle)a.Constructor).GetDeclaringType());
        return "";
    }

    static int Main(string[] args)
    {
        if (args.Length < 1) { Console.Error.WriteLine("usage: ApiListing <assembly.dll> [<out.txt>]"); return 2; }
        using var fs = File.OpenRead(args[0]);
        using var pe = new PEReader(fs);
        var r = pe.GetMetadataReader();
        var p = new Provider(r);
        var lines = new List<string>();
        foreach (var th in r.TypeDefinitions)
        {
            var t = r.GetTypeDefinition(th);
            if (!TypeVisible(r, t)) continue;
            string full = Clean(FullName(r, th));
            var tctx = new Ctx { TypeParams = GenericNames(r, t.GetGenericParameters()) };
            string gen = tctx.TypeParams.Length > 0 ? "<" + string.Join(", ", tctx.TypeParams) + ">" : "";
            string baseName = t.BaseType.IsNil ? "" : Clean(t.BaseType.Kind == HandleKind.TypeDefinition ? FullName(r, (TypeDefinitionHandle)t.BaseType)
                : t.BaseType.Kind == HandleKind.TypeReference ? RefName(r, (TypeReferenceHandle)t.BaseType)
                : r.GetTypeSpecification((TypeSpecificationHandle)t.BaseType).DecodeSignature(p, tctx));
            bool isEnum = baseName == "System.Enum", isStruct = baseName == "System.ValueType", isDelegate = baseName == "System.MulticastDelegate";
            bool isInterface = (t.Attributes & TypeAttributes.Interface) != 0;
            bool isStatic = (t.Attributes & TypeAttributes.Abstract) != 0 && (t.Attributes & TypeAttributes.Sealed) != 0;
            string kind = isEnum ? "enum" : isStruct ? "struct" : isDelegate ? "delegate" : isInterface ? "interface"
                : isStatic ? "static class" : ((t.Attributes & TypeAttributes.Abstract) != 0 ? "abstract class" : (t.Attributes & TypeAttributes.Sealed) != 0 ? "sealed class" : "class");
            var ifaces = t.GetInterfaceImplementations().Select(i => r.GetInterfaceImplementation(i).Interface)
                .Select(h => Clean(h.Kind == HandleKind.TypeDefinition ? FullName(r, (TypeDefinitionHandle)h) : h.Kind == HandleKind.TypeReference ? RefName(r, (TypeReferenceHandle)h)
                    : r.GetTypeSpecification((TypeSpecificationHandle)h).DecodeSignature(p, tctx))).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var bases = new List<string>();
            if (!isEnum && !isStruct && !isDelegate && baseName.Length > 0 && baseName != "System.Object") bases.Add(baseName);
            bases.AddRange(ifaces);
            lines.Add($"{full}{gen} | {kind}{(bases.Count > 0 ? " : " + string.Join(", ", bases) : "")}");
            string shortName = r.GetString(t.Name);
            int tick = shortName.IndexOf('`');
            if (tick >= 0) shortName = shortName.Substring(0, tick);
            foreach (var fh in t.GetFields())
            {
                var f = r.GetFieldDefinition(fh);
                var acc = FieldAccess(f.Attributes);
                if (acc == null || (f.Attributes & FieldAttributes.SpecialName) != 0) continue;
                var fname = r.GetString(f.Name);
                if (isEnum) { lines.Add($"{full}{gen} | value {fname} = {Constant(r, f.GetDefaultValue())}"); continue; }
                var ft = Clean(f.DecodeSignature(p, tctx));
                string cst = (f.Attributes & FieldAttributes.Literal) != 0 ? "const " : (f.Attributes & FieldAttributes.Static) != 0 ? "static " : "";
                string ro = (f.Attributes & FieldAttributes.InitOnly) != 0 ? "readonly " : "";
                string val = (f.Attributes & FieldAttributes.Literal) != 0 ? " = " + Constant(r, f.GetDefaultValue()) : "";
                lines.Add($"{full}{gen} | field {acc} {cst}{ro}{ft} {fname}{val}");
            }
            var accessors = new HashSet<MethodDefinitionHandle>();
            foreach (var ph in t.GetProperties())
            {
                var pr = r.GetPropertyDefinition(ph);
                var acc = pr.GetAccessors();
                var parts = new List<string>();
                bool isStaticProp = false;
                foreach (var (h, word) in new[] { (acc.Getter, "get"), (acc.Setter, "set") })
                {
                    if (h.IsNil) continue;
                    accessors.Add(h);
                    var md = r.GetMethodDefinition(h);
                    var a = Access(md.Attributes);
                    if (a == null) continue;
                    isStaticProp = (md.Attributes & MethodAttributes.Static) != 0;
                    parts.Add(a == "public" ? word : a + " " + word);
                }
                if (parts.Count == 0) continue;
                var sig = pr.DecodeSignature(p, tctx);
                string idx = sig.ParameterTypes.Length > 0 ? "[" + string.Join(", ", sig.ParameterTypes.Select(Clean)) + "]" : "";
                lines.Add($"{full}{gen} | property {(isStaticProp ? "static " : "")}{Clean(sig.ReturnType)} {r.GetString(pr.Name)}{idx} {{ {string.Join("; ", parts)} }}");
            }
            foreach (var eh in t.GetEvents())
            {
                var ev = r.GetEventDefinition(eh);
                var acc = ev.GetAccessors();
                if (!acc.Adder.IsNil) accessors.Add(acc.Adder);
                if (!acc.Remover.IsNil) accessors.Add(acc.Remover);
                if (!acc.Raiser.IsNil) accessors.Add(acc.Raiser);
                var add = acc.Adder.IsNil ? null : Access(r.GetMethodDefinition(acc.Adder).Attributes);
                if (add == null) continue;
                bool st = (r.GetMethodDefinition(acc.Adder).Attributes & MethodAttributes.Static) != 0;
                string et = ev.Type.Kind == HandleKind.TypeDefinition ? FullName(r, (TypeDefinitionHandle)ev.Type)
                    : ev.Type.Kind == HandleKind.TypeReference ? RefName(r, (TypeReferenceHandle)ev.Type)
                    : r.GetTypeSpecification((TypeSpecificationHandle)ev.Type).DecodeSignature(p, tctx);
                lines.Add($"{full}{gen} | event {(st ? "static " : "")}{Clean(et)} {r.GetString(ev.Name)}");
            }
            foreach (var mh in t.GetMethods())
            {
                if (accessors.Contains(mh)) continue;
                var m = r.GetMethodDefinition(mh);
                var a = Access(m.Attributes);
                if (a == null) continue;
                var text = Method(r, p, tctx, m, shortName, out bool special);
                if (text == null) continue;
                if (isDelegate && !text.Contains(" Invoke(")) continue;
                lines.Add($"{full}{gen} | {(a == "public" ? "" : a + " ")}{text}");
            }
        }
        lines.Sort(StringComparer.Ordinal);
        var outText = string.Join("\n", lines) + "\n";
        if (args.Length > 1) File.WriteAllText(args[1], outText, new UTF8Encoding(false));
        else Console.Out.Write(outText);
        return 0;
    }
}
