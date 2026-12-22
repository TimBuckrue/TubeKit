// A stand-in for the parts of HarmonyX that resolve patch targets. HarmonyX itself cannot start on
// the .NET runtime that ships with RETUBED (it expects Mono or .NET Framework), so the tests compile
// the generated targets twice: once against the real 0Harmony.dll, which proves they compile, and
// once against this file, which resolves them by the same rules HarmonyX uses.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace HarmonyLib
{
    public enum MethodType { Normal, Getter, Setter, Constructor, StaticConstructor, Enumerator }
    public enum ArgumentType { Normal, Ref, Out, Pointer }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class HarmonyPatch : Attribute
    {
        public Type declaringType;
        public string methodName;
        public MethodType? methodType;
        public Type[] argumentTypes;

        public HarmonyPatch(Type declaringType, string methodName, Type[] argumentTypes)
        { this.declaringType = declaringType; this.methodName = methodName; this.argumentTypes = argumentTypes; }
        public HarmonyPatch(Type declaringType, string methodName, Type[] argumentTypes, ArgumentType[] argumentVariations)
        { this.declaringType = declaringType; this.methodName = methodName; this.argumentTypes = Apply(argumentTypes, argumentVariations); }
        public HarmonyPatch(Type declaringType, string methodName, MethodType methodType)
        { this.declaringType = declaringType; this.methodName = methodName; this.methodType = methodType; }
        public HarmonyPatch(Type declaringType, MethodType methodType)
        { this.declaringType = declaringType; this.methodType = methodType; }
        public HarmonyPatch(Type declaringType, MethodType methodType, Type[] argumentTypes)
        { this.declaringType = declaringType; this.methodType = methodType; this.argumentTypes = argumentTypes; }
        public HarmonyPatch(Type declaringType, MethodType methodType, Type[] argumentTypes, ArgumentType[] argumentVariations)
        { this.declaringType = declaringType; this.methodType = methodType; this.argumentTypes = Apply(argumentTypes, argumentVariations); }

        // HarmonyMethod.SetArgumentTypes in HarmonyX: Ref and Out become by-ref, Pointer becomes a pointer.
        static Type[] Apply(Type[] types, ArgumentType[] variations)
        {
            var result = new Type[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                var v = variations[i];
                result[i] = v == ArgumentType.Ref || v == ArgumentType.Out ? types[i].MakeByRefType()
                    : v == ArgumentType.Pointer ? types[i].MakePointerType() : types[i];
            }
            return result;
        }

        // PatchTools.GetOriginalMethod in HarmonyX: declared members only.
        public MethodBase Resolve()
        {
            switch (methodType ?? MethodType.Normal)
            {
                case MethodType.Normal:
                    return AccessTools.DeclaredMethod(declaringType, methodName, argumentTypes);
                case MethodType.Getter:
                    return AccessTools.DeclaredPropertyGetter(declaringType, methodName);
                case MethodType.Setter:
                    return AccessTools.DeclaredPropertySetter(declaringType, methodName);
                case MethodType.Constructor:
                    return AccessTools.DeclaredConstructor(declaringType, argumentTypes);
                case MethodType.StaticConstructor:
                    return declaringType.GetConstructors(AccessTools.allDeclared).FirstOrDefault(c => c.IsStatic);
                case MethodType.Enumerator:
                    return AccessTools.EnumeratorMoveNext(AccessTools.DeclaredMethod(declaringType, methodName, argumentTypes));
            }
            return null;
        }
    }

    public static class AccessTools
    {
        public const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
            BindingFlags.Static | BindingFlags.GetField | BindingFlags.SetField | BindingFlags.GetProperty | BindingFlags.SetProperty;
        public const BindingFlags allDeclared = all | BindingFlags.DeclaredOnly;

        public static Type TypeByName(string name)
        {
            var t = Type.GetType(name, false);
            if (t != null) return t;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                t = a.GetType(name, false);
                if (t != null) return t;
            }
            return null;
        }

        static MethodInfo Find(Type type, string name, Type[] parameters, Type[] generics, BindingFlags flags)
        {
            MethodInfo m = parameters == null ? type.GetMethod(name, flags) : type.GetMethod(name, flags, null, parameters, null);
            if (m != null && generics != null) m = m.MakeGenericMethod(generics);
            return m;
        }

        public static MethodInfo DeclaredMethod(Type type, string name, Type[] parameters = null, Type[] generics = null)
            => Find(type, name, parameters, generics, allDeclared);

        public static MethodInfo Method(Type type, string name, Type[] parameters = null, Type[] generics = null)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var m = Find(t, name, parameters, generics, allDeclared);
                if (m != null) return m;
            }
            return null;
        }

        public static ConstructorInfo DeclaredConstructor(Type type, Type[] parameters = null, bool searchForStatic = false)
        {
            var flags = searchForStatic ? allDeclared & ~BindingFlags.Instance : allDeclared & ~BindingFlags.Static;
            return type.GetConstructor(flags, null, parameters ?? Type.EmptyTypes, null);
        }

        public static ConstructorInfo Constructor(Type type, Type[] parameters = null, bool searchForStatic = false)
            => DeclaredConstructor(type, parameters, searchForStatic);

        public static MethodInfo DeclaredPropertyGetter(Type type, string name) => type.GetProperty(name, allDeclared)?.GetGetMethod(true);
        public static MethodInfo DeclaredPropertySetter(Type type, string name) => type.GetProperty(name, allDeclared)?.GetSetMethod(true);
        public static MethodInfo PropertyGetter(Type type, string name) => DeclaredPropertyGetter(type, name);
        public static MethodInfo PropertySetter(Type type, string name) => DeclaredPropertySetter(type, name);

        public static MethodInfo FirstMethod(Type type, Func<MethodInfo, bool> predicate)
            => type.GetMethods(allDeclared).FirstOrDefault(predicate);

        public static ConstructorInfo FirstConstructor(Type type, Func<ConstructorInfo, bool> predicate)
            => type.GetConstructors(allDeclared).FirstOrDefault(predicate);

        public static Type FirstInner(Type type, Func<Type, bool> predicate)
            => type.GetNestedTypes(allDeclared).FirstOrDefault(predicate);

        // HarmonyX: the MoveNext of the enumerator type named by [IteratorStateMachine].
        public static MethodInfo EnumeratorMoveNext(MethodBase method)
        {
            var attr = method.GetCustomAttributes(false)
                .FirstOrDefault(a => a.GetType().Name == "IteratorStateMachineAttribute");
            if (attr == null) return null;
            var t = (Type)attr.GetType().GetProperty("StateMachineType").GetValue(attr);
            return t.GetMethod("MoveNext", allDeclared);
        }
    }

    public static class Resolver
    {
        public static MethodBase Of(Type patchClass)
        {
            var attr = (HarmonyPatch)patchClass.GetCustomAttributes(typeof(HarmonyPatch), false).FirstOrDefault();
            return attr?.Resolve();
        }
    }
}
