using System;
using System.Collections.Generic;

namespace DualShockCompat;

public enum VirtualEmulationMode
{
    DualShock4,
    Xbox360
}

public enum TargetControl
{
    Cross,
    Circle,
    Square,
    Triangle,
    L1,
    R1,
    L2,
    R2,
    Share,
    Options,
    L3,
    R3,
    Ps,
    TouchpadClick,
    DpadUp,
    DpadDown,
    DpadLeft,
    DpadRight,
    LeftStickX,
    LeftStickY,
    RightStickX,
    RightStickY
}

public enum RawInputKind
{
    None,
    Button,
    PovDirection,
    AxisFull,
    AxisPositive,
    AxisNegative
}

public enum RawAxis
{
    X,
    Y,
    Z,
    RotationX,
    RotationY,
    RotationZ,
    Slider0,
    Slider1
}

public sealed class InputBinding
{
    public RawInputKind Kind { get; set; } = RawInputKind.None;
    public int Index { get; set; }
    public RawAxis Axis { get; set; } = RawAxis.X;
    public bool Invert { get; set; }

    public InputBinding Clone() => new()
    {
        Kind = Kind,
        Index = Index,
        Axis = Axis,
        Invert = Invert
    };

    public string ToDisplayString() => Kind switch
    {
        RawInputKind.Button => $"Botao {Index + 1}",
        RawInputKind.PovDirection => Index switch
        {
            0 => "Hat/POV Cima",
            1 => "Hat/POV Direita",
            2 => "Hat/POV Baixo",
            3 => "Hat/POV Esquerda",
            _ => $"Hat/POV {Index}"
        },
        RawInputKind.AxisFull => Invert ? $"Eixo {AxisName(Axis)} (Invertido)" : $"Eixo {AxisName(Axis)}",
        RawInputKind.AxisPositive => $"Eixo {AxisName(Axis)} (+)",
        RawInputKind.AxisNegative => $"Eixo {AxisName(Axis)} (-)",
        _ => "Nao mapeado"
    };

    private static string AxisName(RawAxis axis) => axis switch
    {
        RawAxis.X => "X",
        RawAxis.Y => "Y",
        RawAxis.Z => "Z",
        RawAxis.RotationX => "Rx",
        RawAxis.RotationY => "Ry",
        RawAxis.RotationZ => "Rz",
        RawAxis.Slider0 => "Slider 0",
        RawAxis.Slider1 => "Slider 1",
        _ => axis.ToString()
    };
}

public sealed class ControllerProfile
{
    public string DeviceKey { get; set; } = string.Empty;
    public string ProfileName { get; set; } = "Padrao";
    public VirtualEmulationMode EmulationMode { get; set; } = VirtualEmulationMode.DualShock4;
    public int StickDeadzonePercent { get; set; } = 8;
    public bool InvertLeftY { get; set; }
    public bool InvertRightY { get; set; }
    public Dictionary<string, InputBinding> Bindings { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public InputBinding GetBinding(TargetControl control)
    {
        if (Bindings.TryGetValue(control.ToString(), out var b))
        {
            return b;
        }
        return new InputBinding();
    }

    public void SetBinding(TargetControl control, InputBinding binding)
    {
        Bindings[control.ToString()] = binding;
    }

    public ControllerProfile CloneForDevice(string newDeviceKey)
    {
        var copy = new ControllerProfile
        {
            DeviceKey = newDeviceKey,
            ProfileName = ProfileName,
            EmulationMode = EmulationMode,
            StickDeadzonePercent = StickDeadzonePercent,
            InvertLeftY = InvertLeftY,
            InvertRightY = InvertRightY
        };
        foreach (var kv in Bindings)
        {
            copy.Bindings[kv.Key] = kv.Value.Clone();
        }
        return copy;
    }
}

public struct NormalizedGamepadState
{
    public bool Cross;
    public bool Circle;
    public bool Square;
    public bool Triangle;
    public bool L1;
    public bool R1;
    public bool L2Digital;
    public bool R2Digital;
    public bool Share;
    public bool Options;
    public bool L3;
    public bool R3;
    public bool Ps;
    public bool Touchpad;
    public bool DpadUp;
    public bool DpadDown;
    public bool DpadLeft;
    public bool DpadRight;

    public float Lx;
    public float Ly;
    public float Rx;
    public float Ry;
    public byte L2Analog;
    public byte R2Analog;

    public static NormalizedGamepadState Neutral => new();

    public byte ToDpadByte()
    {
        if (DpadUp && DpadRight) return 1;
        if (DpadRight && DpadDown) return 3;
        if (DpadDown && DpadLeft) return 5;
        if (DpadLeft && DpadUp) return 7;
        if (DpadUp) return 0;
        if (DpadRight) return 2;
        if (DpadDown) return 4;
        if (DpadLeft) return 6;
        return 8;
    }

    public static byte AxisFloatToByte(float value)
    {
        float clamped = Math.Clamp(value, -1f, 1f);
        return (byte)Math.Clamp((int)Math.Round((clamped + 1f) * 127.5f), 0, 255);
    }

    public static short AxisFloatToXboxShort(float value, bool invert)
    {
        float clamped = Math.Clamp(invert ? -value : value, -1f, 1f);
        if (Math.Abs(clamped) < 0.004f) return 0;
        int scaled = (int)Math.Round(clamped * 32767f);
        return (short)Math.Clamp(scaled, short.MinValue, short.MaxValue);
    }
}

public static class ControlMetadata
{
    public static readonly TargetControl[] AllControls =
    {
        TargetControl.Cross,
        TargetControl.Circle,
        TargetControl.Square,
        TargetControl.Triangle,
        TargetControl.DpadUp,
        TargetControl.DpadDown,
        TargetControl.DpadLeft,
        TargetControl.DpadRight,
        TargetControl.L1,
        TargetControl.R1,
        TargetControl.L2,
        TargetControl.R2,
        TargetControl.Share,
        TargetControl.Options,
        TargetControl.L3,
        TargetControl.R3,
        TargetControl.Ps,
        TargetControl.TouchpadClick,
        TargetControl.LeftStickX,
        TargetControl.LeftStickY,
        TargetControl.RightStickX,
        TargetControl.RightStickY
    };

    public static bool IsStickAxis(TargetControl c) => c is
        TargetControl.LeftStickX or TargetControl.LeftStickY or
        TargetControl.RightStickX or TargetControl.RightStickY;

    public static bool IsTrigger(TargetControl c) => c is TargetControl.L2 or TargetControl.R2;

    public static string GetDisplayName(TargetControl c) => c switch
    {
        TargetControl.Cross => "X (Cruz)",
        TargetControl.Circle => "Circulo (Bola)",
        TargetControl.Square => "Quadrado",
        TargetControl.Triangle => "Triangulo",
        TargetControl.L1 => "L1 (Ombro Esq.)",
        TargetControl.R1 => "R1 (Ombro Dir.)",
        TargetControl.L2 => "L2 (Gatilho Esq.)",
        TargetControl.R2 => "R2 (Gatilho Dir.)",
        TargetControl.Share => "Share / Select",
        TargetControl.Options => "Options / Start",
        TargetControl.L3 => "L3 (Clique Esq.)",
        TargetControl.R3 => "R3 (Clique Dir.)",
        TargetControl.Ps => "Botao PS / Home",
        TargetControl.TouchpadClick => "Clique Touchpad",
        TargetControl.DpadUp => "D-Pad Cima",
        TargetControl.DpadDown => "D-Pad Baixo",
        TargetControl.DpadLeft => "D-Pad Esquerda",
        TargetControl.DpadRight => "D-Pad Direita",
        TargetControl.LeftStickX => "Analogico Esq. (Esq./Dir.)",
        TargetControl.LeftStickY => "Analogico Esq. (Cima/Baixo)",
        TargetControl.RightStickX => "Analogico Dir. (Esq./Dir.)",
        TargetControl.RightStickY => "Analogico Dir. (Cima/Baixo)",
        _ => c.ToString()
    };

    public static string GetWizardPrompt(TargetControl c) => c switch
    {
        TargetControl.Cross => "Pressione o botao X (ou equivalente inferior, ex: A)",
        TargetControl.Circle => "Pressione o botao Circulo / Bola (equivalente direito, ex: B)",
        TargetControl.Square => "Pressione o botao Quadrado (equivalente esquerdo, ex: X)",
        TargetControl.Triangle => "Pressione o botao Triangulo (equivalente superior, ex: Y)",
        TargetControl.DpadUp => "Pressione D-Pad para CIMA",
        TargetControl.DpadDown => "Pressione D-Pad para BAIXO",
        TargetControl.DpadLeft => "Pressione D-Pad para ESQUERDA",
        TargetControl.DpadRight => "Pressione D-Pad para DIREITA",
        TargetControl.L1 => "Pressione o botao L1 / LB",
        TargetControl.R1 => "Pressione o botao R1 / RB",
        TargetControl.L2 => "Pressione ou aperte o gatilho L2 / LT",
        TargetControl.R2 => "Pressione ou aperte o gatilho R2 / RT",
        TargetControl.Share => "Pressione o botao SELECT / SHARE",
        TargetControl.Options => "Pressione o botao START / OPTIONS",
        TargetControl.L3 => "Clique para dentro o analogico ESQUERDO (L3)",
        TargetControl.R3 => "Clique para dentro o analogico DIREITO (R3)",
        TargetControl.Ps => "Pressione o botao HOME / MODE (ou clique Pular se nao tiver)",
        TargetControl.TouchpadClick => "Pressione o botao extra/Touchpad (ou clique Pular)",
        TargetControl.LeftStickX => "Mova o analogico ESQUERDO totalmente para a DIREITA",
        TargetControl.LeftStickY => "Mova o analogico ESQUERDO totalmente para BAIXO",
        TargetControl.RightStickX => "Mova o analogico DIREITO totalmente para a DIREITA",
        TargetControl.RightStickY => "Mova o analogico DIREITO totalmente para BAIXO",
        _ => $"Ative: {GetDisplayName(c)}"
    };
}
