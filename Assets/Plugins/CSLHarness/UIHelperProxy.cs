#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Builds, at runtime, a class that implements ICities.UIHelperBase and forwards every
    /// call to <see cref="HelperDispatcher"/>. Doing it with Reflection.Emit means the harness
    /// never has to be compiled against the exact member list of the game's interface, and it
    /// does not need Assembly-CSharp.dll (where the game's real UIHelper lives; that one also
    /// depends on prefab templates that only exist inside the game).
    /// </summary>
    public static class UIHelperProxy
    {
        private const string AssemblyTitle = "CSLHarnessProxies";

        private static Type proxyType;
        private static Type proxyFor;

        public static object Create(Type iface, HelperDispatcher dispatcher)
        {
            if (proxyType == null || proxyFor != iface)
            {
                proxyType = Build(iface);
                proxyFor = iface;
            }
            return Activator.CreateInstance(proxyType, new object[] { dispatcher });
        }

        public static Type Build(Type iface)
        {
            AssemblyBuilder assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName(AssemblyTitle), AssemblyBuilderAccess.Run);
            ModuleBuilder module = assembly.DefineDynamicModule(AssemblyTitle);
            const TypeAttributes publicClass = TypeAttributes.Public | TypeAttributes.Class;
            TypeBuilder proxy = module.DefineType("UIHelperProxyImpl", publicClass, typeof(object), new Type[] { iface });

            FieldBuilder target = proxy.DefineField("target", typeof(HelperDispatcher), FieldAttributes.Public);

            Type[] constructorParameters = { typeof(HelperDispatcher) };
            ConstructorBuilder constructor = proxy.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, constructorParameters);
            ILGenerator constructorCode = constructor.GetILGenerator();
            constructorCode.Emit(OpCodes.Ldarg_0);
            constructorCode.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes));
            constructorCode.Emit(OpCodes.Ldarg_0);
            constructorCode.Emit(OpCodes.Ldarg_1);
            constructorCode.Emit(OpCodes.Stfld, target);
            constructorCode.Emit(OpCodes.Ret);

            MethodInfo invoke = typeof(HelperDispatcher).GetMethod("Invoke");

            List<Type> interfaces = new List<Type> { iface };
            interfaces.AddRange(iface.GetInterfaces());

            foreach (Type type in interfaces)
            {
                foreach (MethodInfo method in type.GetMethods())
                {
                    ParameterInfo[] parameters = method.GetParameters();
                    Type[] parameterTypes = new Type[parameters.Length];

                    for (int i = 0; i < parameters.Length; i++) parameterTypes[i] = parameters[i].ParameterType;

                    const MethodAttributes attributes = MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Final
                        | MethodAttributes.HideBySig | MethodAttributes.NewSlot;
                    MethodBuilder implementation = proxy.DefineMethod(method.Name, attributes, method.ReturnType, parameterTypes);

                    ILGenerator code = implementation.GetILGenerator();
                    code.Emit(OpCodes.Ldarg_0);
                    code.Emit(OpCodes.Ldfld, target);
                    code.Emit(OpCodes.Ldstr, method.Name);
                    code.Emit(OpCodes.Ldc_I4, parameters.Length);
                    code.Emit(OpCodes.Newarr, typeof(object));

                    for (int i = 0; i < parameters.Length; i++)
                    {
                        code.Emit(OpCodes.Dup);
                        code.Emit(OpCodes.Ldc_I4, i);
                        code.Emit(OpCodes.Ldarg, (short)(i + 1));
                        if (parameterTypes[i].IsValueType) code.Emit(OpCodes.Box, parameterTypes[i]);
                        code.Emit(OpCodes.Stelem_Ref);
                    }

                    code.Emit(OpCodes.Callvirt, invoke);

                    if (method.ReturnType == typeof(void))
                    {
                        code.Emit(OpCodes.Pop);
                    }
                    else if (method.ReturnType.IsValueType)
                    {
                        code.Emit(OpCodes.Unbox_Any, method.ReturnType);
                    }
                    else if (method.ReturnType != typeof(object))
                    {
                        code.Emit(OpCodes.Castclass, method.ReturnType);
                    }
                    code.Emit(OpCodes.Ret);

                    proxy.DefineMethodOverride(implementation, method);
                }
            }
            return proxy.CreateType();
        }
    }

    /// <summary>
    /// Receives every UIHelperBase call by name and builds a matching control. The controls use
    /// the harness atlas, so they look different from the game's but behave the same way.
    /// Dropdowns are approximated by a button that cycles through the options (the return value
    /// is a UIButton, not a UIDropDown). Unknown methods are logged and skipped.
    /// </summary>
    public class HelperDispatcher
    {
        readonly UIEnvironment env;
        readonly UIComponent root;
        readonly Type iface;
        readonly float width;

        public HelperDispatcher(UIEnvironment env, UIComponent root, Type iface, float width)
        {
            this.env = env;
            this.root = root;
            this.iface = iface;
            this.width = width;
        }

        public object Invoke(string method, object[] a)
        {
            try
            {
                switch (method)
                {
                    case "AddButton": return AddButton((string)a[0], (Delegate)a[1]);
                    case "AddCheckbox": return AddCheckbox((string)a[0], (bool)a[1], (Delegate)a[2]);
                    case "AddDropdown": return AddDropdown((string)a[0], (string[])a[1], (int)a[2], (Delegate)a[3]);
                    case "AddSlider": return AddSlider((string)a[0], (float)a[1], (float)a[2], (float)a[3], (float)a[4], (Delegate)a[5]);
                    case "AddSpace": return AddSpace((int)a[0]);
                    case "AddTextfield": return AddTextfield((string)a[0], (string)a[1], (Delegate)a[2], (Delegate)a[3]);
                    case "AddGroup": return AddGroup((string)a[0]);
                }
            }
            catch (Exception e)
            {
                HarnessLog.Add("UIHelper." + method + " failed: " + e.GetType().Name + ": " + e.Message);
                return null;
            }

            HarnessLog.Add("UIHelper." + method + " is not supported by the harness and was skipped.");
            return null;
        }

        public static void Fire(Delegate d, params object[] args)
        {
            if (d == null) return;
            try
            {
                d.DynamicInvoke(args);
            }
            catch (TargetInvocationException e)
            {
                Exception inner = e.InnerException ?? e;
                HarnessLog.Add("Callback threw " + inner.GetType().Name + ": " + inner.Message + "\n" + inner.StackTrace);
            }
            catch (Exception e)
            {
                HarnessLog.Add("Callback could not be invoked: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ controls

        private object AddButton(string text, Delegate callback)
        {
            UIButton button = env.CreateButton(root, text, new Vector2(width, 32f));
            button.eventClick += delegate (UIComponent c, UIMouseEventParameter p) { Fire(callback); };
            return button;
        }

        private object AddCheckbox(string text, bool defaultValue, Delegate callback)
        {
            UICheckBox box = root.AddUIComponent<UICheckBox>();
            box.size = new Vector2(width, 24f);

            UISprite frame = box.AddUIComponent<UISprite>();
            frame.atlas = env.DefaultAtlas;
            frame.spriteName = UIEnvironment.SpriteButton;
            frame.size = new Vector2(20f, 20f);
            frame.relativePosition = new Vector3(0f, 2f);
            frame.isInteractive = false;

            UISprite tick = frame.AddUIComponent<UISprite>();
            tick.atlas = env.DefaultAtlas;
            tick.spriteName = UIEnvironment.SpriteWhite;
            tick.size = new Vector2(10f, 10f);
            tick.relativePosition = new Vector3(5f, 5f);
            tick.isInteractive = false;
            box.checkedBoxObject = tick;

            UILabel label = env.CreateLabel(box, text);
            label.relativePosition = new Vector3(28f, 3f);
            box.label = label;

            box.isChecked = defaultValue;
            box.eventCheckChanged += delegate (UIComponent c, bool value) { Fire(callback, value); };
            return box;
        }

        private object AddDropdown(string text, string[] options, int defaultSelection, Delegate callback)
        {
            if (options == null) options = new string[0];

            int index = options.Length == 0 ? 0 : Mathf.Clamp(defaultSelection, 0, options.Length - 1);
            UIButton button = env.CreateButton(root, "", new Vector2(width, 32f));

            Refresh(button, text, options, index);

            button.eventClick += delegate (UIComponent c, UIMouseEventParameter p)
            {
                if (options.Length == 0) return;
                index = (index + 1) % options.Length;
                Refresh(button, text, options, index);
                Fire(callback, index);
            };

            return button;
        }

        private static void Refresh(UIButton button, string text, string[] options, int index)
        {
            button.text = text + ": " + (options.Length > 0 ? options[index] : "(empty)");
        }

        private object AddSlider(string text, float min, float max, float step, float defaultValue, Delegate callback)
        {
            UIPanel row = root.AddUIComponent<UIPanel>();
            row.size = new Vector2(width, 46f);

            UILabel label = env.CreateLabel(row, text + ": " + defaultValue);
            label.relativePosition = Vector3.zero;

            UISlider slider = row.AddUIComponent<UISlider>();
            slider.atlas = env.DefaultAtlas;
            slider.backgroundSprite = UIEnvironment.SpriteTitle;
            slider.size = new Vector2(width, 12f);
            slider.relativePosition = new Vector3(0f, 28f);

            UISprite thumb = slider.AddUIComponent<UISprite>();
            thumb.atlas = env.DefaultAtlas;
            thumb.spriteName = UIEnvironment.SpriteButtonHover;
            thumb.size = new Vector2(14f, 20f);
            thumb.isInteractive = false;
            slider.thumbObject = thumb;

            slider.minValue = min;
            slider.maxValue = max;
            slider.stepSize = step;
            slider.value = defaultValue;
            slider.eventValueChanged += delegate (UIComponent c, float value)
            {
                label.text = text + ": " + value;
                Fire(callback, value);
            };
            return slider;
        }

        private object AddSpace(int height)
        {
            UIPanel space = root.AddUIComponent<UIPanel>();
            space.size = new Vector2(width, height);
            space.isInteractive = false;
            return space;
        }

        private object AddTextfield(string name, string defaultContent, Delegate onChanged, Delegate onSubmitted)
        {
            UIPanel row = root.AddUIComponent<UIPanel>();
            row.size = new Vector2(width, 54f);

            UILabel label = env.CreateLabel(row, name);
            label.relativePosition = Vector3.zero;

            UITextField field = row.AddUIComponent<UITextField>();
            field.atlas = env.DefaultAtlas;
            field.font = env.DefaultFont;
            field.size = new Vector2(width, 28f);
            field.relativePosition = new Vector3(0f, 24f);
            field.normalBgSprite = UIEnvironment.SpriteTitle;
            field.focusedBgSprite = UIEnvironment.SpriteButtonDown;
            field.selectionSprite = UIEnvironment.SpriteButtonHover;
            field.textColor = Color.white;
            field.padding = new RectOffset(6, 6, 6, 4);
            field.builtinKeyNavigation = true;
            field.text = defaultContent ?? "";

            field.eventTextChanged += delegate (UIComponent c, string value) { Fire(onChanged, value); };
            field.eventTextSubmitted += delegate (UIComponent c, string value) { Fire(onSubmitted, value); };
            return field;
        }

        private object AddGroup(string name)
        {
            UIPanel group = root.AddUIComponent<UIPanel>();
            group.atlas = env.DefaultAtlas;
            group.backgroundSprite = UIEnvironment.SpriteStub;
            group.width = width;
            group.padding = new RectOffset(8, 8, 8, 8);
            group.autoLayout = true;
            group.autoLayoutDirection = LayoutDirection.Vertical;
            group.autoLayoutPadding = new RectOffset(0, 0, 0, 6);
            group.autoFitChildrenVertically = true;

            UILabel title = env.CreateLabel(group, name);
            title.textColor = new Color32(170, 200, 255, 255);

            return UIHelperProxy.Create(iface, new HelperDispatcher(env, group, iface, width - 16f));
        }
    }
}
#endif
