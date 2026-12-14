using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CoopBridge
{
    /// <summary>
    /// 把改写影子 CodeInstruction 的 Transpiler 适配成 Harmony 要的真 Transpiler：签名是
    /// <c>IEnumerable&lt;真CI&gt;(IEnumerable&lt;真CI&gt;)</c>，真 CI 类型只能运行时反射拿到，故用 AssemblyBuilder 现场生成。
    /// netstandard2.0 编译面没有 System.Reflection.Emit，生成全程走反射。
    /// </summary>
    internal static class TranspilerAdapter
    {
        private const string RealInstructionTypeName = "HarmonyLib.CodeInstruction";
        private const string FieldOpcode = "opcode";
        private const string FieldOperand = "operand";
        private const int MaxBaseDepth = 8;

        private static readonly object Gate = new object();
        private static readonly Dictionary<string, MethodInfo> Cache = new Dictionary<string, MethodInfo>();
        private static readonly EmitApi Emit = new EmitApi();
        private static int _nextId;

        /// <summary>0Harmony 里真的 HarmonyLib.CodeInstruction；拿不到就返回 null。</summary>
        internal static Type RealInstructionType
        {
            get
            {
                Assembly assembly = HarmonyHost.HarmonyAssembly;
                if (assembly == null)
                {
                    Log.Error("[harmony] 找不到已加载的 0Harmony，Transpiler 补丁不可用");
                    return null;
                }
                Type type = assembly.GetType(RealInstructionTypeName, false);
                if (type == null)
                {
                    Log.Error("[harmony] 0Harmony 里没有 " + RealInstructionTypeName + "，Transpiler 补丁不可用");
                }
                return type;
            }
        }

        /// <summary>按 (transpiler, 影子类型) 缓存生成好的适配器；失败返回 null，由调用方记一条补丁失败。</summary>
        internal static MethodInfo BuildAdapter(MethodInfo transpiler, Type shadowType)
        {
            if (transpiler == null || shadowType == null)
            {
                return null;
            }
            Type realType = RealInstructionType;
            if (realType == null)
            {
                return null;
            }
            // 不能用 ToString()：不同补丁类里的 Transpiler 签名相同，ToString 不含声明类型，会把适配器串到别的补丁上。
            string key = transpiler.DeclaringType.FullName + "::" + transpiler.Name + "#" + transpiler.MetadataToken
                         + "|" + shadowType.AssemblyQualifiedName + "|" + realType.Assembly.FullName;
            lock (Gate)
            {
                MethodInfo cached;
                if (Cache.TryGetValue(key, out cached))
                {
                    return cached;
                }
                MethodInfo built = Build(transpiler, shadowType, realType);
                if (built != null)
                {
                    Cache[key] = built;
                }
                return built;
            }
        }

        /// <summary>生成适配器方法；realType 是真 HarmonyLib.CodeInstruction。</summary>
        internal static MethodInfo Build(MethodInfo transpiler, Type shadowType, Type realType)
        {
            if (!Emit.Prepare())
            {
                return null;
            }
            try
            {
                MethodInfo adapter = Emit.CreateAdapter(transpiler, shadowType, realType);
                if (adapter == null)
                {
                    Log.Error("[harmony] transpiler 适配器生成失败 " + Describe(transpiler));
                    return null;
                }
                Log.Debug("[harmony] transpiler 适配器已生成 " + adapter.DeclaringType.Name + "." + adapter.Name + " -> " + Describe(transpiler));
                return adapter;
            }
            catch (Exception e)
            {
                Log.Error("[harmony] transpiler 适配器生成失败 " + Describe(transpiler), Unwrap(e));
                return null;
            }
        }

        /// <summary>
        /// 适配器方法体：把真指令转成影子指令 → 调模组的 Transpiler → 转回真指令。
        /// 任何失败都返回原指令列表，不把异常抛给 Harmony。
        /// </summary>
        internal static object RunTranspiler(object realInstructions, MethodInfo transpiler, Type shadowType)
        {
            try
            {
                if (realInstructions == null || transpiler == null || shadowType == null)
                {
                    Log.Error("[harmony] transpiler 适配器参数为空，跳过改写");
                    return realInstructions;
                }
                Type realType = RealInstructionType;
                if (realType == null)
                {
                    return realInstructions;
                }
                FieldInfo realOpcode = FindField(realType, FieldOpcode);
                FieldInfo realOperand = FindField(realType, FieldOperand);
                if (realOpcode == null)
                {
                    Log.Error("[harmony] " + realType.FullName + " 找不到 opcode 字段，跳过改写");
                    return realInstructions;
                }

                // 还原到原真指令对象：新建对象会丢 labels/blocks，Harmony 重发射时报 "Bad label content in ILGenerator"。
                Dictionary<object, object> origin = new Dictionary<object, object>(ReferenceComparer.Instance);
                Type shadowListType = typeof(List<>).MakeGenericType(shadowType);
                IList shadowInput = (IList)Activator.CreateInstance(shadowListType);
                int converted = 0;
                foreach (object instruction in (IEnumerable)realInstructions)
                {
                    object shadow = CreateInstruction(shadowType, ReadField(realOpcode, instruction), ReadField(realOperand, instruction));
                    if (shadow == null)
                    {
                        Log.Error("[harmony] 影子指令 " + shadowType.FullName + " 构造失败，跳过改写");
                        return realInstructions;
                    }
                    shadowInput.Add(shadow);
                    origin[shadow] = instruction;
                    converted++;
                }

                object returned = transpiler.Invoke(null, new object[] { shadowInput });
                if (returned == null)
                {
                    Log.Error("[harmony] transpiler " + Describe(transpiler) + " 返回 null，跳过改写");
                    return realInstructions;
                }

                Type realListType = typeof(List<>).MakeGenericType(realType);
                IList realOutput = (IList)Activator.CreateInstance(realListType);
                int reused = 0;
                int added = 0;
                foreach (object instruction in (IEnumerable)returned)
                {
                    if (instruction == null)
                    {
                        Log.Error("[harmony] transpiler " + Describe(transpiler) + " 输出了 null 指令，跳过改写");
                        return realInstructions;
                    }
                    object opcode = ReadField(realOpcode, instruction);
                    object operand = ReadField(realOperand, instruction);
                    object original;
                    if (origin.TryGetValue(instruction, out original))
                    {
                        WriteField(realType, original, FieldOpcode, opcode);
                        WriteField(realType, original, FieldOperand, operand);
                        realOutput.Add(original);
                        reused++;
                        continue;
                    }
                    object real = CreateInstruction(realType, opcode, operand);
                    if (real == null)
                    {
                        Log.Error("[harmony] 真指令 " + realType.FullName + " 构造失败，跳过改写");
                        return realInstructions;
                    }
                    realOutput.Add(real);
                    added++;
                }
                Log.Debug("[harmony] transpiler " + Describe(transpiler) + " 改写 " + converted + " 条指令，输出 " + realOutput.Count + " 条（复用原指令 " + reused + "，新建 " + added + "）");
                return realOutput;
            }
            catch (Exception e)
            {
                Log.Error("[harmony] transpiler " + Describe(transpiler) + " 执行失败，保留原指令", Unwrap(e));
                return realInstructions;
            }
        }

        /// <summary>读一条指令的字段：字段声明的类型对得上就直接读，否则按名字在实例类型上重找（影子类型与真类型不同名空间但同成员名）。</summary>
        private static object ReadField(FieldInfo field, object instance)
        {
            try
            {
                if (instance == null)
                {
                    return null;
                }
                Type instanceType = instance.GetType();
                if (field != null && field.DeclaringType != null && field.DeclaringType.IsAssignableFrom(instanceType))
                {
                    return field.GetValue(instance);
                }
                FieldInfo located = FindField(instanceType, field == null ? FieldOpcode : field.Name);
                return located == null ? null : located.GetValue(instance);
            }
            catch (Exception e)
            {
                Log.Error("[harmony] 读取指令字段 " + (field == null ? "<null>" : field.Name) + " 失败", Unwrap(e));
                return null;
            }
        }

        /// <summary>光有 opcode/operand 的构造器优先，其次 (opcode)、无参 + 逐字段赋值。</summary>
        private static object CreateInstruction(Type type, object opcode, object operand)
        {
            try
            {
                Type opcodeType = opcode == null ? null : opcode.GetType();
                if (opcodeType != null)
                {
                    ConstructorInfo full = type.GetConstructor(new[] { opcodeType, typeof(object) });
                    if (full != null)
                    {
                        return full.Invoke(new object[] { opcode, operand });
                    }
                    ConstructorInfo opcodeOnly = type.GetConstructor(new[] { opcodeType });
                    if (opcodeOnly != null)
                    {
                        object created = opcodeOnly.Invoke(new object[] { opcode });
                        WriteField(type, created, FieldOperand, operand);
                        return created;
                    }
                }
                object bare = Activator.CreateInstance(type);
                WriteField(type, bare, FieldOpcode, opcode);
                WriteField(type, bare, FieldOperand, operand);
                return bare;
            }
            catch (Exception e)
            {
                Log.Error("[harmony] 构造 " + type.FullName + " 失败", Unwrap(e));
                return null;
            }
        }

        private static void WriteField(Type type, object instance, string name, object value)
        {
            if (instance == null)
            {
                return;
            }
            FieldInfo field = FindField(instance.GetType(), name);
            if (field == null)
            {
                field = FindField(type, name);
            }
            if (field == null)
            {
                return;
            }
            if (value == null && field.FieldType.IsValueType)
            {
                return;
            }
            try
            {
                field.SetValue(instance, value);
            }
            catch (Exception e)
            {
                Log.Error("[harmony] 写指令字段 " + name + " 失败", Unwrap(e));
            }
        }

        /// <summary>按引用比较：影子类型的 Equals 是模组代码，不能当作字典键语义。</summary>
        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            internal static readonly ReferenceComparer Instance = new ReferenceComparer();

            bool IEqualityComparer<object>.Equals(object x, object y)
            {
                return object.ReferenceEquals(x, y);
            }

            int IEqualityComparer<object>.GetHashCode(object obj)
            {
                return RuntimeHelpers.GetHashCode(obj);
            }
        }

        /// <summary>public 与非 public 一起找；找不到再从基类往上找。</summary>
        private static FieldInfo FindField(Type type, string name)
        {
            Type current = type;
            int depth = 0;
            while (current != null && depth < MaxBaseDepth)
            {
                try
                {
                    FieldInfo field = current.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (field != null)
                    {
                        return field;
                    }
                }
                catch (Exception)
                {
                    return null;
                }
                current = current.BaseType;
                depth++;
            }
            return null;
        }

        private static string Describe(MethodInfo method)
        {
            if (method == null)
            {
                return "<null>";
            }
            try
            {
                return method.DeclaringType == null ? method.Name : method.DeclaringType.FullName + "." + method.Name;
            }
            catch (Exception)
            {
                return "<method>";
            }
        }

        private static Exception Unwrap(Exception e)
        {
            TargetInvocationException invocation = e as TargetInvocationException;
            if (invocation != null && invocation.InnerException != null)
            {
                return invocation.InnerException;
            }
            return e;
        }

        /// <summary>
        /// netstandard2.0 编译面没有 System.Reflection.Emit，运行时按类型全名反射取；
        /// 静态字段与方法只解析一次，之后每次生成适配器只是反射调用。
        /// </summary>
        private sealed class EmitApi
        {
            private readonly object _gate = new object();
            private bool _ready;
            private bool _failed;

            private Type _accessType;
            private Type _opCodeType;
            private MethodInfo _defineAssembly;
            private MethodInfo _defineModule;
            private MethodInfo _defineType;
            private MethodInfo _defineField;
            private MethodInfo _defineMethod;
            private MethodInfo _getIlGenerator;
            private MethodInfo _createType;
            private MethodInfo _emitOpCode;
            private MethodInfo _emitField;
            private MethodInfo _emitMethod;
            private MethodInfo _emitType;
            private object _accessRun;
            private object _opLdarg0;
            private object _opLdsfld;
            private object _opCallvirt;
            private object _opCastclass;
            private object _opRet;
            private object _module;

            internal bool Prepare()
            {
                if (_ready)
                {
                    return true;
                }
                if (_failed)
                {
                    return false;
                }
                lock (_gate)
                {
                    if (_ready)
                    {
                        return true;
                    }
                    if (_failed)
                    {
                        return false;
                    }
                    try
                    {
                        Type assemblyBuilder = FindType("System.Reflection.Emit.AssemblyBuilder");
                        Type moduleBuilder = FindType("System.Reflection.Emit.ModuleBuilder");
                        Type typeBuilder = FindType("System.Reflection.Emit.TypeBuilder");
                        Type methodBuilder = FindType("System.Reflection.Emit.MethodBuilder");
                        Type ilGenerator = FindType("System.Reflection.Emit.ILGenerator");
                        Type opCodes = FindType("System.Reflection.Emit.OpCodes");
                        _accessType = FindType("System.Reflection.Emit.AssemblyBuilderAccess");
                        string missingTypes = DescribeMissing(new object[]
                        {
                            "AssemblyBuilder", assemblyBuilder,
                            "ModuleBuilder", moduleBuilder,
                            "TypeBuilder", typeBuilder,
                            "MethodBuilder", methodBuilder,
                            "ILGenerator", ilGenerator,
                            "OpCodes", opCodes,
                            "AssemblyBuilderAccess", _accessType
                        });
                        if (missingTypes.Length > 0)
                        {
                            _failed = true;
                            Log.Error("[harmony] 运行时缺少 System.Reflection.Emit 类型（" + missingTypes + "），Transpiler 补丁不可用");
                            return false;
                        }

                        FieldInfo sample = opCodes.GetField("Ldarg_0", BindingFlags.Public | BindingFlags.Static);
                        if (sample == null)
                        {
                            _failed = true;
                            Log.Error("[harmony] System.Reflection.Emit.OpCodes 里没有 Ldarg_0");
                            return false;
                        }
                        _opCodeType = sample.FieldType;
                        _opLdarg0 = sample.GetValue(null);
                        _opLdsfld = OpCodeValue(opCodes, "Ldsfld");
                        _opCallvirt = OpCodeValue(opCodes, "Callvirt");
                        _opCastclass = OpCodeValue(opCodes, "Castclass");
                        _opRet = OpCodeValue(opCodes, "Ret");
                        _accessRun = Enum.Parse(_accessType, "Run");

                        _defineAssembly = assemblyBuilder.GetMethod("DefineDynamicAssembly", new[] { typeof(AssemblyName), _accessType });
                        _defineModule = assemblyBuilder.GetMethod("DefineDynamicModule", new[] { typeof(string) });
                        _defineType = moduleBuilder.GetMethod("DefineType", new[] { typeof(string), typeof(TypeAttributes) });
                        _defineField = typeBuilder.GetMethod("DefineField", new[] { typeof(string), typeof(Type), typeof(FieldAttributes) });
                        _defineMethod = typeBuilder.GetMethod("DefineMethod", new[] { typeof(string), typeof(MethodAttributes), typeof(Type), typeof(Type[]) });
                        _getIlGenerator = methodBuilder.GetMethod("GetILGenerator", Type.EmptyTypes);
                        _createType = typeBuilder.GetMethod("CreateType", Type.EmptyTypes);
                        _emitOpCode = ilGenerator.GetMethod("Emit", new[] { _opCodeType });
                        _emitField = ilGenerator.GetMethod("Emit", new[] { _opCodeType, typeof(FieldInfo) });
                        _emitMethod = ilGenerator.GetMethod("Emit", new[] { _opCodeType, typeof(MethodInfo) });
                        _emitType = ilGenerator.GetMethod("Emit", new[] { _opCodeType, typeof(Type) });
                        string missingApis = DescribeMissing(new object[]
                        {
                            "DefineDynamicAssembly", _defineAssembly,
                            "DefineDynamicModule", _defineModule,
                            "DefineType", _defineType,
                            "DefineField", _defineField,
                            "DefineMethod", _defineMethod,
                            "GetILGenerator", _getIlGenerator,
                            "CreateType", _createType,
                            "Emit(OpCode)", _emitOpCode,
                            "Emit(OpCode,FieldInfo)", _emitField,
                            "Emit(OpCode,MethodInfo)", _emitMethod,
                            "Emit(OpCode,Type)", _emitType
                        });
                        if (missingApis.Length > 0)
                        {
                            _failed = true;
                            Log.Error("[harmony] System.Reflection.Emit 的 API 形状对不上（" + missingApis + "）");
                            return false;
                        }
                        _ready = true;
                        Log.Debug("[harmony] System.Reflection.Emit 反射就绪（" + assemblyBuilder.Assembly.GetName().Name + "）");
                        return true;
                    }
                    catch (Exception e)
                    {
                        _failed = true;
                        Log.Error("[harmony] 反射 System.Reflection.Emit 失败，Transpiler 补丁不可用", Unwrap(e));
                        return false;
                    }
                }
            }

            /// <summary>
            /// IL：ldsfld Runner → ldarg.0 → callvirt Func&lt;object,object&gt;::Invoke → castclass IEnumerable&lt;真CI&gt; → ret
            /// </summary>
            internal MethodInfo CreateAdapter(MethodInfo transpiler, Type shadowType, Type realType)
            {
                Type enumerable = typeof(IEnumerable<>).MakeGenericType(realType);
                lock (_gate)
                {
                    object module = GetModule();
                    if (module == null)
                    {
                        return null;
                    }
                    _nextId++;
                    string typeName = "TranspilerAdapter" + _nextId;
                    object typeBuilder = _defineType.Invoke(module, new object[] { typeName, TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed });
                    object runnerField = _defineField.Invoke(typeBuilder, new object[] { "Runner", typeof(Func<object, object>), FieldAttributes.Public | FieldAttributes.Static });
                    object methodBuilder = _defineMethod.Invoke(typeBuilder, new object[]
                    {
                        "Adapt",
                        MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig,
                        enumerable,
                        new Type[] { enumerable }
                    });
                    object il = _getIlGenerator.Invoke(methodBuilder, null);
                    _emitField.Invoke(il, new object[] { _opLdsfld, runnerField });
                    _emitOpCode.Invoke(il, new object[] { _opLdarg0 });
                    _emitMethod.Invoke(il, new object[] { _opCallvirt, typeof(Func<object, object>).GetMethod("Invoke") });
                    _emitType.Invoke(il, new object[] { _opCastclass, enumerable });
                    _emitOpCode.Invoke(il, new object[] { _opRet });
                    Type built = (Type)_createType.Invoke(typeBuilder, null);
                    if (built == null)
                    {
                        return null;
                    }
                    FieldInfo runner = built.GetField("Runner", BindingFlags.Public | BindingFlags.Static);
                    MethodInfo adapt = built.GetMethod("Adapt", BindingFlags.Public | BindingFlags.Static);
                    if (runner == null || adapt == null)
                    {
                        Log.Error("[harmony] 生成的适配器 " + typeName + " 找不到 Runner/Adapt");
                        return null;
                    }
                    runner.SetValue(null, new Func<object, object>(delegate (object instructions)
                    {
                        return RunTranspiler(instructions, transpiler, shadowType);
                    }));
                    return adapt;
                }
            }

            private object GetModule()
            {
                if (_module != null)
                {
                    return _module;
                }
                object assembly = _defineAssembly.Invoke(null, new object[] { new AssemblyName("CoopBridge.TranspilerAdapters"), _accessRun });
                _module = _defineModule.Invoke(assembly, new object[] { "CoopBridge.TranspilerAdapters" });
                return _module;
            }

            private object OpCodeValue(Type opCodes, string name)
            {
                FieldInfo field = opCodes.GetField(name, BindingFlags.Public | BindingFlags.Static);
                if (field == null || field.FieldType != _opCodeType)
                {
                    throw new MissingFieldException(opCodes.FullName, name);
                }
                return field.GetValue(null);
            }

            /// <summary>把 [名字, 对象, 名字, 对象…] 里为 null 的那些名字拼出来。</summary>
            private static string DescribeMissing(object[] pairs)
            {
                List<string> names = new List<string>();
                for (int i = 0; i + 1 < pairs.Length; i += 2)
                {
                    if (pairs[i + 1] == null)
                    {
                        names.Add(pairs[i] as string ?? "<null>");
                    }
                }
                return string.Join(",", names.ToArray());
            }

            private static Type FindType(string fullName)
            {
                Type found = TryGet(fullName);
                if (found != null)
                {
                    return found;
                }
                string[] assemblies = new string[] { "mscorlib", "System.Reflection.Emit", "System.Private.CoreLib", "netstandard" };
                for (int i = 0; i < assemblies.Length; i++)
                {
                    found = TryGet(fullName + ", " + assemblies[i]);
                    if (found != null)
                    {
                        return found;
                    }
                }
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    try
                    {
                        found = loaded[i].GetType(fullName, false);
                    }
                    catch (Exception)
                    {
                        found = null;
                    }
                    if (found != null)
                    {
                        return found;
                    }
                }
                return null;
            }

            private static Type TryGet(string name)
            {
                try
                {
                    return Type.GetType(name, false);
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }
    }
}
