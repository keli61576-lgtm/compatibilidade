using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DualShockCompat;

public static class PresetLibrary
{
    public static readonly string[] PresetNames =
    {
        "Generico Bluetooth / Android (Ipega / Terios / Mocute)",
        "Generico DirectInput Classico (PS2 / PS3 USB e BT)",
        "Nintendo Switch / Pro Generico",
        "Xbox / XInput Padrao"
    };

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static string StorePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DualShockCompat",
        "profiles.json");

    public static ControllerProfile CreatePreset(string presetName, string deviceKey = "")
    {
        if (presetName.Contains("DirectInput Classico", StringComparison.OrdinalIgnoreCase))
        {
            return BuildClassicDirectInput(deviceKey, presetName);
        }
        if (presetName.Contains("Nintendo", StringComparison.OrdinalIgnoreCase))
        {
            return BuildSwitchGeneric(deviceKey, presetName);
        }
        if (presetName.Contains("Xbox", StringComparison.OrdinalIgnoreCase))
        {
            return BuildXboxStandard(deviceKey, presetName);
        }
        return BuildBluetoothAndroidGeneric(deviceKey, presetName);
    }

    private static ControllerProfile BuildBluetoothAndroidGeneric(string deviceKey, string name)
    {
        // Many Bluetooth Android/Ipega/Terios HID gamepads map face buttons across B1..B5 (0,1,3,4),
        // shoulders at 6/7, triggers at 8/9 or Z/Rz, Share/Options at 10/11, L3/R3 at 13/14,
        // and right stick on Z + RotationZ.
        var p = new ControllerProfile
        {
            DeviceKey = deviceKey,
            ProfileName = name,
            EmulationMode = VirtualEmulationMode.DualShock4,
            StickDeadzonePercent = 8
        };
        SetBtn(p, TargetControl.Cross, 0);
        SetBtn(p, TargetControl.Circle, 1);
        SetBtn(p, TargetControl.Square, 3);
        SetBtn(p, TargetControl.Triangle, 4);
        SetBtn(p, TargetControl.L1, 6);
        SetBtn(p, TargetControl.R1, 7);
        SetBtn(p, TargetControl.L2, 8);
        SetBtn(p, TargetControl.R2, 9);
        SetBtn(p, TargetControl.Share, 10);
        SetBtn(p, TargetControl.Options, 11);
        SetBtn(p, TargetControl.Ps, 12);
        SetBtn(p, TargetControl.L3, 13);
        SetBtn(p, TargetControl.R3, 14);
        BindCommonDpadAndSticks(p, RawAxis.Z, RawAxis.RotationZ);
        return p;
    }

    private static ControllerProfile BuildClassicDirectInput(string deviceKey, string name)
    {
        // Classic Twin USB / PS2 / PS3 clones:
        // B1=Triangle, B2=Circle, B3=Cross, B4=Square; L1=4, R1=5, L2=6, R2=7, Select=8, Start=9, L3=10, R3=11.
        var p = new ControllerProfile
        {
            DeviceKey = deviceKey,
            ProfileName = name,
            EmulationMode = VirtualEmulationMode.DualShock4,
            StickDeadzonePercent = 8
        };
        SetBtn(p, TargetControl.Triangle, 0);
        SetBtn(p, TargetControl.Circle, 1);
        SetBtn(p, TargetControl.Cross, 2);
        SetBtn(p, TargetControl.Square, 3);
        SetBtn(p, TargetControl.L1, 4);
        SetBtn(p, TargetControl.R1, 5);
        SetBtn(p, TargetControl.L2, 6);
        SetBtn(p, TargetControl.R2, 7);
        SetBtn(p, TargetControl.Share, 8);
        SetBtn(p, TargetControl.Options, 9);
        SetBtn(p, TargetControl.L3, 10);
        SetBtn(p, TargetControl.R3, 11);
        SetBtn(p, TargetControl.Ps, 12);
        BindCommonDpadAndSticks(p, RawAxis.Z, RawAxis.RotationZ);
        return p;
    }

    private static ControllerProfile BuildSwitchGeneric(string deviceKey, string name)
    {
        // Switch Pro layout physically swaps B/A and Y/X relative to PlayStation positions.
        var p = new ControllerProfile
        {
            DeviceKey = deviceKey,
            ProfileName = name,
            EmulationMode = VirtualEmulationMode.DualShock4,
            StickDeadzonePercent = 8
        };
        SetBtn(p, TargetControl.Circle, 1);   // A (right) -> Circle
        SetBtn(p, TargetControl.Cross, 0);    // B (bottom) -> Cross
        SetBtn(p, TargetControl.Triangle, 3); // X (top) -> Triangle
        SetBtn(p, TargetControl.Square, 2);   // Y (left) -> Square
        SetBtn(p, TargetControl.L1, 4);
        SetBtn(p, TargetControl.R1, 5);
        SetBtn(p, TargetControl.L2, 6);
        SetBtn(p, TargetControl.R2, 7);
        SetBtn(p, TargetControl.Share, 8);
        SetBtn(p, TargetControl.Options, 9);
        SetBtn(p, TargetControl.L3, 10);
        SetBtn(p, TargetControl.R3, 11);
        SetBtn(p, TargetControl.Ps, 12);
        SetBtn(p, TargetControl.TouchpadClick, 13);
        BindCommonDpadAndSticks(p, RawAxis.RotationX, RawAxis.RotationY);
        return p;
    }

    private static ControllerProfile BuildXboxStandard(string deviceKey, string name)
    {
        // Standard DirectInput projection of Xbox-style Bluetooth/USB controllers:
        // A=0, B=1, X=2, Y=3, LB=4, RB=5, Back=6, Start=7, L3=8, R3=9;
        // Right stick Rx/Ry, shared Z axis for triggers (positive=LT, negative=RT).
        var p = new ControllerProfile
        {
            DeviceKey = deviceKey,
            ProfileName = name,
            EmulationMode = VirtualEmulationMode.DualShock4,
            StickDeadzonePercent = 8
        };
        SetBtn(p, TargetControl.Cross, 0);
        SetBtn(p, TargetControl.Circle, 1);
        SetBtn(p, TargetControl.Square, 2);
        SetBtn(p, TargetControl.Triangle, 3);
        SetBtn(p, TargetControl.L1, 4);
        SetBtn(p, TargetControl.R1, 5);
        SetBtn(p, TargetControl.Share, 6);
        SetBtn(p, TargetControl.Options, 7);
        SetBtn(p, TargetControl.L3, 8);
        SetBtn(p, TargetControl.R3, 9);
        SetBtn(p, TargetControl.Ps, 10);
        p.SetBinding(TargetControl.L2, new InputBinding { Kind = RawInputKind.AxisPositive, Axis = RawAxis.Z });
        p.SetBinding(TargetControl.R2, new InputBinding { Kind = RawInputKind.AxisNegative, Axis = RawAxis.Z });
        BindCommonDpadAndSticks(p, RawAxis.RotationX, RawAxis.RotationY);
        return p;
    }

    private static void SetBtn(ControllerProfile p, TargetControl c, int buttonIdx)
    {
        p.SetBinding(c, new InputBinding { Kind = RawInputKind.Button, Index = buttonIdx });
    }

    private static void BindCommonDpadAndSticks(ControllerProfile p, RawAxis rx, RawAxis ry)
    {
        p.SetBinding(TargetControl.DpadUp, new InputBinding { Kind = RawInputKind.PovDirection, Index = 0 });
        p.SetBinding(TargetControl.DpadRight, new InputBinding { Kind = RawInputKind.PovDirection, Index = 1 });
        p.SetBinding(TargetControl.DpadDown, new InputBinding { Kind = RawInputKind.PovDirection, Index = 2 });
        p.SetBinding(TargetControl.DpadLeft, new InputBinding { Kind = RawInputKind.PovDirection, Index = 3 });

        p.SetBinding(TargetControl.LeftStickX, new InputBinding { Kind = RawInputKind.AxisFull, Axis = RawAxis.X });
        p.SetBinding(TargetControl.LeftStickY, new InputBinding { Kind = RawInputKind.AxisFull, Axis = RawAxis.Y });
        p.SetBinding(TargetControl.RightStickX, new InputBinding { Kind = RawInputKind.AxisFull, Axis = rx });
        p.SetBinding(TargetControl.RightStickY, new InputBinding { Kind = RawInputKind.AxisFull, Axis = ry });
    }

    public static Dictionary<string, ControllerProfile> LoadAll()
    {
        try
        {
            if (!File.Exists(StorePath)) return new Dictionary<string, ControllerProfile>(StringComparer.OrdinalIgnoreCase);
            string json = File.ReadAllText(StorePath);
            var list = JsonSerializer.Deserialize<List<ControllerProfile>>(json, JsonOpts);
            var map = new Dictionary<string, ControllerProfile>(StringComparer.OrdinalIgnoreCase);
            if (list != null)
            {
                foreach (var p in list)
                {
                    if (!string.IsNullOrWhiteSpace(p.DeviceKey))
                    {
                        map[p.DeviceKey] = p;
                    }
                }
            }
            return map;
        }
        catch
        {
            return new Dictionary<string, ControllerProfile>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static ControllerProfile? GetProfileForDevice(string deviceKey)
    {
        if (string.IsNullOrWhiteSpace(deviceKey)) return null;
        var map = LoadAll();
        return map.TryGetValue(deviceKey, out var p) ? p : null;
    }

    public static void SaveProfile(ControllerProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.DeviceKey)) return;
        try
        {
            var map = LoadAll();
            map[profile.DeviceKey] = profile;
            string? dir = Path.GetDirectoryName(StorePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var list = new List<ControllerProfile>(map.Values);
            File.WriteAllText(StorePath, JsonSerializer.Serialize(list, JsonOpts));
        }
        catch
        {
        }
    }
}
