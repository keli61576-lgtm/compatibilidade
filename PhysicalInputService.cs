using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using SharpDX;
using SharpDX.DirectInput;

namespace DualShockCompat;

public sealed record PhysicalDeviceInfo(
    Guid InstanceGuid,
    Guid ProductGuid,
    string Name,
    string DeviceKey);

public sealed class InputBaseline
{
    public bool[] Buttons { get; init; } = Array.Empty<bool>();
    public int PovAngle { get; init; } = -1;
    public int[] Axes { get; init; } = new int[8];
}

public sealed class PhysicalInputService : IDisposable
{
    private readonly DirectInput _directInput = new();
    private readonly object _sync = new();

    private Joystick? _joystick;
    private PhysicalDeviceInfo? _activeDevice;
    private Thread? _pollThread;
    private volatile bool _running;
    private volatile bool _disposed;
    private JoystickState? _latestRaw;
    private string _status = "Nenhum controle fisico selecionado";

    public event Action<JoystickState>? RawStateUpdated;
    public event Action<string>? StatusChanged;

    public PhysicalDeviceInfo? ActiveDevice => _activeDevice;
    public string StatusMessage => _status;

    public JoystickState? GetLatestRawSnapshot()
    {
        lock (_sync)
        {
            return _latestRaw;
        }
    }

    public HashSet<Guid> GetAttachedDeviceGuids()
    {
        var set = new HashSet<Guid>();
        try
        {
            foreach (DeviceInstance dev in _directInput.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly))
            {
                set.Add(dev.InstanceGuid);
            }
        }
        catch
        {
        }
        return set;
    }

    public List<PhysicalDeviceInfo> ListPhysicalControllers(ISet<Guid>? excludedInstanceGuids)
    {
        var list = new List<PhysicalDeviceInfo>();
        try
        {
            foreach (DeviceInstance dev in _directInput.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly))
            {
                if (excludedInstanceGuids != null && excludedInstanceGuids.Contains(dev.InstanceGuid))
                {
                    continue;
                }
                string cleanName = string.IsNullOrWhiteSpace(dev.ProductName)
                    ? (string.IsNullOrWhiteSpace(dev.InstanceName) ? "Controle Generico" : dev.InstanceName.Trim())
                    : dev.ProductName.Trim();
                string key = $"{dev.ProductGuid:N}_{cleanName}";
                list.Add(new PhysicalDeviceInfo(dev.InstanceGuid, dev.ProductGuid, cleanName, key));
            }
        }
        catch
        {
        }
        return list;
    }

    public bool StartListening(PhysicalDeviceInfo device, IntPtr windowHandle)
    {
        StopListening();
        lock (_sync)
        {
            try
            {
                var joy = new Joystick(_directInput, device.InstanceGuid);
                if (windowHandle != IntPtr.Zero)
                {
                    joy.SetCooperativeLevel(windowHandle, CooperativeLevel.Background | CooperativeLevel.NonExclusive);
                }
                joy.Properties.AxisMode = DeviceAxisMode.Absolute;
                foreach (DeviceObjectInstance obj in joy.GetObjects(DeviceObjectTypeFlags.Axis))
                {
                    try
                    {
                        joy.GetObjectPropertiesById(obj.ObjectId).Range = new InputRange(0, 65535);
                    }
                    catch
                    {
                    }
                }
                joy.Acquire();

                _joystick = joy;
                _activeDevice = device;
                _running = true;
                SetStatus($"Conectado ao controle fisico: {device.Name}");

                _pollThread = new Thread(PollLoop)
                {
                    IsBackground = true,
                    Name = "PhysicalInputPoll",
                    Priority = ThreadPriority.AboveNormal
                };
                _pollThread.Start();
                return true;
            }
            catch (Exception ex)
            {
                SetStatus($"Falha ao abrir {device.Name}: {ex.Message}");
                return false;
            }
        }
    }

    public void StopListening()
    {
        _running = false;
        var t = _pollThread;
        _pollThread = null;
        if (t != null && t.IsAlive && Thread.CurrentThread != t)
        {
            try { t.Join(300); } catch { }
        }

        lock (_sync)
        {
            if (_joystick != null)
            {
                try { _joystick.Unacquire(); } catch { }
                try { _joystick.Dispose(); } catch { }
                _joystick = null;
            }
            _activeDevice = null;
            _latestRaw = null;
        }
    }

    private void PollLoop()
    {
        while (_running && !_disposed)
        {
            Joystick? joy;
            lock (_sync)
            {
                joy = _joystick;
            }
            if (joy == null) break;

            try
            {
                joy.Poll();
                JoystickState st = joy.GetCurrentState();
                lock (_sync)
                {
                    _latestRaw = st;
                }
                RawStateUpdated?.Invoke(st);
            }
            catch (SharpDXException)
            {
                try
                {
                    joy.Acquire();
                }
                catch
                {
                    Thread.Sleep(180);
                }
            }
            catch
            {
                Thread.Sleep(50);
            }

            Thread.Sleep(4);
        }
    }

    private void SetStatus(string msg)
    {
        _status = msg;
        StatusChanged?.Invoke(msg);
    }

    public static NormalizedGamepadState EvaluateState(JoystickState raw, ControllerProfile profile)
    {
        var s = NormalizedGamepadState.Neutral;
        float deadzone = Math.Clamp(profile.StickDeadzonePercent, 0, 40) / 100f;

        s.Cross = EvalDigital(raw, profile.GetBinding(TargetControl.Cross));
        s.Circle = EvalDigital(raw, profile.GetBinding(TargetControl.Circle));
        s.Square = EvalDigital(raw, profile.GetBinding(TargetControl.Square));
        s.Triangle = EvalDigital(raw, profile.GetBinding(TargetControl.Triangle));
        s.L1 = EvalDigital(raw, profile.GetBinding(TargetControl.L1));
        s.R1 = EvalDigital(raw, profile.GetBinding(TargetControl.R1));
        s.Share = EvalDigital(raw, profile.GetBinding(TargetControl.Share));
        s.Options = EvalDigital(raw, profile.GetBinding(TargetControl.Options));
        s.L3 = EvalDigital(raw, profile.GetBinding(TargetControl.L3));
        s.R3 = EvalDigital(raw, profile.GetBinding(TargetControl.R3));
        s.Ps = EvalDigital(raw, profile.GetBinding(TargetControl.Ps));
        s.Touchpad = EvalDigital(raw, profile.GetBinding(TargetControl.TouchpadClick));

        s.DpadUp = EvalDigital(raw, profile.GetBinding(TargetControl.DpadUp));
        s.DpadRight = EvalDigital(raw, profile.GetBinding(TargetControl.DpadRight));
        s.DpadDown = EvalDigital(raw, profile.GetBinding(TargetControl.DpadDown));
        s.DpadLeft = EvalDigital(raw, profile.GetBinding(TargetControl.DpadLeft));

        float l2 = EvalTrigger(raw, profile.GetBinding(TargetControl.L2));
        float r2 = EvalTrigger(raw, profile.GetBinding(TargetControl.R2));
        s.L2Analog = (byte)Math.Clamp((int)Math.Round(l2 * 255f), 0, 255);
        s.R2Analog = (byte)Math.Clamp((int)Math.Round(r2 * 255f), 0, 255);
        s.L2Digital = s.L2Analog > 45;
        s.R2Digital = s.R2Analog > 45;

        float rawLx = EvalAxis(raw, profile.GetBinding(TargetControl.LeftStickX));
        float rawLy = EvalAxis(raw, profile.GetBinding(TargetControl.LeftStickY));
        if (profile.InvertLeftY) rawLy = -rawLy;
        (s.Lx, s.Ly) = ApplyRadialDeadzone(rawLx, rawLy, deadzone);

        float rawRx = EvalAxis(raw, profile.GetBinding(TargetControl.RightStickX));
        float rawRy = EvalAxis(raw, profile.GetBinding(TargetControl.RightStickY));
        if (profile.InvertRightY) rawRy = -rawRy;
        (s.Rx, s.Ry) = ApplyRadialDeadzone(rawRx, rawRy, deadzone);

        return s;
    }

    private static (float X, float Y) ApplyRadialDeadzone(float x, float y, float dz)
    {
        float mag = MathF.Sqrt(x * x + y * y);
        if (mag <= dz) return (0f, 0f);
        float scaled = Math.Min(1f, (mag - dz) / Math.Max(0.01f, 1f - dz));
        float k = scaled / mag;
        return (Math.Clamp(x * k, -1f, 1f), Math.Clamp(y * k, -1f, 1f));
    }

    private static bool EvalDigital(JoystickState raw, InputBinding b)
    {
        switch (b.Kind)
        {
            case RawInputKind.Button:
            {
                bool[] btns = raw.Buttons;
                return b.Index >= 0 && b.Index < btns.Length && btns[b.Index];
            }
            case RawInputKind.PovDirection:
            {
                int[] povs = raw.PointOfViewControllers;
                if (povs.Length == 0) return false;
                int angle = povs[0];
                if (angle < 0) return false;
                return b.Index switch
                {
                    0 => angle <= 4500 || angle >= 31500,
                    1 => angle >= 4500 && angle <= 13500,
                    2 => angle >= 13500 && angle <= 22500,
                    3 => angle >= 22500 && angle <= 31500,
                    _ => false
                };
            }
            case RawInputKind.AxisPositive:
                return GetRawAxisValue(raw, b.Axis) > 44000;
            case RawInputKind.AxisNegative:
                return GetRawAxisValue(raw, b.Axis) < 21000;
            default:
                return false;
        }
    }

    private static float EvalTrigger(JoystickState raw, InputBinding b)
    {
        switch (b.Kind)
        {
            case RawInputKind.Button:
            case RawInputKind.PovDirection:
                return EvalDigital(raw, b) ? 1f : 0f;
            case RawInputKind.AxisPositive:
            {
                int v = GetRawAxisValue(raw, b.Axis);
                if (v <= 34500) return 0f;
                return Math.Clamp((v - 34500) / 31035f, 0f, 1f);
            }
            case RawInputKind.AxisNegative:
            {
                int v = GetRawAxisValue(raw, b.Axis);
                if (v >= 31000) return 0f;
                return Math.Clamp((31000 - v) / 31000f, 0f, 1f);
            }
            case RawInputKind.AxisFull:
            {
                int v = GetRawAxisValue(raw, b.Axis);
                if (b.Invert) v = 65535 - v;
                return v <= 2000 ? 0f : Math.Clamp(v / 65535f, 0f, 1f);
            }
            default:
                return 0f;
        }
    }

    private static float EvalAxis(JoystickState raw, InputBinding b)
    {
        if (b.Kind == RawInputKind.AxisFull)
        {
            int v = GetRawAxisValue(raw, b.Axis);
            float n = (v - 32767.5f) / 32767.5f;
            if (b.Invert) n = -n;
            return Math.Clamp(n, -1f, 1f);
        }
        return 0f;
    }

    public static int GetRawAxisValue(JoystickState raw, RawAxis axis) => axis switch
    {
        RawAxis.X => raw.X,
        RawAxis.Y => raw.Y,
        RawAxis.Z => raw.Z,
        RawAxis.RotationX => raw.RotationX,
        RawAxis.RotationY => raw.RotationY,
        RawAxis.RotationZ => raw.RotationZ,
        RawAxis.Slider0 => raw.Sliders.Length > 0 ? raw.Sliders[0] : 32768,
        RawAxis.Slider1 => raw.Sliders.Length > 1 ? raw.Sliders[1] : 32768,
        _ => 32768
    };

    public static InputBaseline CaptureBaseline(JoystickState raw)
    {
        bool[] rawBtns = raw.Buttons;
        var btns = new bool[rawBtns.Length];
        Array.Copy(rawBtns, btns, rawBtns.Length);
        int pov = raw.PointOfViewControllers.Length > 0 ? raw.PointOfViewControllers[0] : -1;
        var axes = new int[8];
        for (int i = 0; i < 8; i++)
        {
            axes[i] = GetRawAxisValue(raw, (RawAxis)i);
        }
        return new InputBaseline { Buttons = btns, PovAngle = pov, Axes = axes };
    }

    public static InputBinding? DetectChangedInput(JoystickState raw, InputBaseline baseline, TargetControl target)
    {
        bool expectStickAxis = ControlMetadata.IsStickAxis(target);
        bool expectTrigger = ControlMetadata.IsTrigger(target);

        if (!expectStickAxis)
        {
            bool[] curBtns = raw.Buttons;
            for (int i = 0; i < curBtns.Length; i++)
            {
                bool wasPressed = i < baseline.Buttons.Length && baseline.Buttons[i];
                if (curBtns[i] && !wasPressed)
                {
                    return new InputBinding { Kind = RawInputKind.Button, Index = i };
                }
            }

            int pov = raw.PointOfViewControllers.Length > 0 ? raw.PointOfViewControllers[0] : -1;
            if (pov >= 0 && pov != baseline.PovAngle)
            {
                int dir = pov switch
                {
                    <= 2250 or >= 33750 => 0,
                    >= 6750 and <= 11250 => 1,
                    >= 15750 and <= 20250 => 2,
                    >= 24750 and <= 29250 => 3,
                    _ => -1
                };
                if (dir >= 0)
                {
                    return new InputBinding { Kind = RawInputKind.PovDirection, Index = dir };
                }
            }
        }

        int bestAxisIdx = -1;
        int bestDelta = 15000;
        int bestVal = 32768;
        int bestBase = 32768;

        for (int i = 0; i < 8; i++)
        {
            int cur = GetRawAxisValue(raw, (RawAxis)i);
            int baseVal = baseline.Axes[i];
            int delta = Math.Abs(cur - baseVal);
            if (delta > bestDelta)
            {
                bestDelta = delta;
                bestAxisIdx = i;
                bestVal = cur;
                bestBase = baseVal;
            }
        }

        if (bestAxisIdx >= 0)
        {
            var ax = (RawAxis)bestAxisIdx;
            if (expectStickAxis)
            {
                // Wizard asks user to push Right or Down (positive direction in DirectInput/DS4).
                // If raw axis moved below center instead, record Invert = true.
                bool invert = bestVal < bestBase;
                return new InputBinding { Kind = RawInputKind.AxisFull, Axis = ax, Invert = invert };
            }
            if (expectTrigger && bestBase < 8000 && bestVal > 45000)
            {
                return new InputBinding { Kind = RawInputKind.AxisFull, Axis = ax, Invert = false };
            }
            return new InputBinding
            {
                Kind = bestVal >= bestBase ? RawInputKind.AxisPositive : RawInputKind.AxisNegative,
                Axis = ax
            };
        }

        return null;
    }

    public static string FormatRawDiagnostics(JoystickState raw)
    {
        var sb = new StringBuilder();
        sb.Append("Botoes ativos: ");
        bool anyBtn = false;
        for (int i = 0; i < raw.Buttons.Length; i++)
        {
            if (raw.Buttons[i])
            {
                if (anyBtn) sb.Append(", ");
                sb.Append(i + 1);
                anyBtn = true;
            }
        }
        if (!anyBtn) sb.Append("nenhum");

        int pov = raw.PointOfViewControllers.Length > 0 ? raw.PointOfViewControllers[0] : -1;
        sb.Append(pov >= 0 ? $"  |  POV: {pov / 100}deg" : "  |  POV: centro");

        sb.Append($"  |  X:{ToPct(raw.X)}% Y:{ToPct(raw.Y)}% Z:{ToPct(raw.Z)}% Rx:{ToPct(raw.RotationX)}% Ry:{ToPct(raw.RotationY)}% Rz:{ToPct(raw.RotationZ)}%");
        return sb.ToString();
    }

    private static int ToPct(int rawVal) => (int)Math.Round((rawVal - 32767.5) / 327.675);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopListening();
        try { _directInput.Dispose(); } catch { }
    }
}
