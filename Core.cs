#nullable enable

using System;
using System.Linq;
using System.Reflection;
using MelonLoader;

[assembly: MelonInfo(typeof(MegabonkTimerReset.Core), "Megabonk Timer Reset", "1.0.0", "br0kenpixel")]
[assembly: MelonGame("Ved", "Megabonk")]

namespace MegabonkTimerReset;

public sealed class Core : MelonMod
{
    private FieldInfo? _stageTimerField;
    private PropertyInfo? _stageTimerProperty;

    private MethodInfo? _getKeyDownMethod;
    private object? _tKeyCode;

    private DateTime _lastReset = DateTime.MinValue;

    public override void OnInitializeMelon()
    {
        TryBindInput();
        TryBindStageTimer();

        LoggerInstance.Msg("Loaded. Press O during a run to reset the stage timer.");
    }

    public override void OnUpdate()
    {
        if (!IsTPressed())
            return;

        // Debounce.
        if ((DateTime.UtcNow - _lastReset).TotalMilliseconds < 250)
            return;

        _lastReset = DateTime.UtcNow;
        ResetStageTimer();
    }

    private bool IsTPressed()
    {
        if (_getKeyDownMethod == null || _tKeyCode == null)
            TryBindInput();

        if (_getKeyDownMethod == null || _tKeyCode == null)
            return false;

        try
        {
            return (bool)_getKeyDownMethod.Invoke(null, new[] { _tKeyCode })!;
        }
        catch
        {
            return false;
        }
    }

    private void ResetStageTimer()
    {
        if (_stageTimerField == null && _stageTimerProperty == null)
            TryBindStageTimer();

        try
        {
            if (_stageTimerField != null)
            {
                _stageTimerField.SetValue(null, 0f);
                LoggerInstance.Msg("stageTimer reset to 0.");
                return;
            }

            if (_stageTimerProperty != null)
            {
                _stageTimerProperty.SetValue(null, 0f);
                LoggerInstance.Msg("stageTimer reset to 0.");
                return;
            }

            LoggerInstance.Error("Could not find MyTime.stageTimer.");
        }
        catch (Exception ex)
        {
            LoggerInstance.Error($"Failed to reset stageTimer: {ex}");
        }
    }

    private void TryBindInput()
    {
        Type? inputType = FindType("UnityEngine.Input");
        Type? keyCodeType = FindType("UnityEngine.KeyCode");

        if (inputType == null || keyCodeType == null)
        {
            LoggerInstance.Warning("Could not bind UnityEngine.Input / UnityEngine.KeyCode yet.");
            return;
        }

        _tKeyCode = Enum.Parse(keyCodeType, "O");

        _getKeyDownMethod = inputType
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m =>
            {
                if (m.Name != "GetKeyDown")
                    return false;

                ParameterInfo[] parameters = m.GetParameters();
                return parameters.Length == 1 && parameters[0].ParameterType == keyCodeType;
            });

        if (_getKeyDownMethod == null)
            LoggerInstance.Warning("Could not bind Input.GetKeyDown(KeyCode).");
        else
            LoggerInstance.Msg("Successfully bound to keycode");
    }

    private void TryBindStageTimer()
    {
        const BindingFlags flags =
            BindingFlags.Public |
            BindingFlags.NonPublic |
            BindingFlags.Static;

        Type? myTimeType =
            FindType("Il2CppAssets.Scripts.Utility.MyTime") ??
            FindType("Assets.Scripts.Utility.MyTime") ??
            FindType("MyTime");

        if (myTimeType == null)
        {
            myTimeType = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(SafeGetTypes)
                .FirstOrDefault(t => t.Name == "MyTime");
        }

        if (myTimeType == null)
        {
            LoggerInstance.Error("Could not find MyTime type.");
            return;
        }

        _stageTimerField = myTimeType.GetField("stageTimer", flags);

        if (_stageTimerField != null)
        {
            LoggerInstance.Msg($"Bound field: {myTimeType.FullName}.stageTimer");
            return;
        }

        _stageTimerProperty = myTimeType.GetProperty("stageTimer", flags);

        if (_stageTimerProperty != null)
        {
            LoggerInstance.Msg($"Bound property: {myTimeType.FullName}.stageTimer");
            return;
        }

        LoggerInstance.Error($"Found {myTimeType.FullName}, but not stageTimer.");
    }

    private static Type? FindType(string fullName)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                Type? type = assembly.GetType(fullName, throwOnError: false);
                if (type != null)
                    return type;
            }
            catch
            {
                // Ignore bad/generated assemblies.
            }
        }

        return null;
    }

    private static Type[] SafeGetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t != null).Cast<Type>().ToArray();
        }
        catch
        {
            return Array.Empty<Type>();
        }
    }
}