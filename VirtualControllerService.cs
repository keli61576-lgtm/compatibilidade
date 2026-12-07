using System;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.DualShock4;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace DualShockCompat;

public sealed class VirtualControllerService : IDisposable
{
    private readonly object _sync = new();
    private ViGEmClient? _client;
    private IDualShock4Controller? _ds4;
    private IXbox360Controller? _xbox;
    private VirtualEmulationMode _mode = VirtualEmulationMode.DualShock4;

    public bool IsDriverReady { get; private set; }
    public bool IsConnected { get; private set; }
    public VirtualEmulationMode Mode => _mode;
    public string StatusMessage { get; private set; } = "Aguardando ativacao...";

    public bool Connect(VirtualEmulationMode mode)
    {
        lock (_sync)
        {
            DisconnectControllersLocked();
            _mode = mode;

            try
            {
                _client ??= new ViGEmClient();

                if (mode == VirtualEmulationMode.DualShock4)
                {
                    var ds4 = _client.CreateDualShock4Controller();
                    ds4.AutoSubmitReport = false;
                    ds4.Connect();
                    _ds4 = ds4;
                    StatusMessage = "Controle Virtual DualShock 4 ativo (compativel com Steam e jogos PlayStation)";
                }
                else
                {
                    var xbox = _client.CreateXbox360Controller();
                    xbox.AutoSubmitReport = false;
                    xbox.Connect();
                    _xbox = xbox;
                    StatusMessage = "Controle Virtual Xbox 360 ativo (compativel com todos jogos fora da Steam)";
                }

                IsDriverReady = true;
                IsConnected = true;
                SubmitLocked(NormalizedGamepadState.Neutral);
                return true;
            }
            catch (VigemBusNotFoundException)
            {
                IsDriverReady = false;
                IsConnected = false;
                StatusMessage = "Driver ViGEmBus nao encontrado! Clique em 'Baixar ViGEmBus' para instalar.";
                return false;
            }
            catch (Exception ex)
            {
                IsDriverReady = false;
                IsConnected = false;
                StatusMessage = $"Erro ao criar controle virtual: {ex.Message}";
                return false;
            }
        }
    }

    public void Disconnect()
    {
        lock (_sync)
        {
            DisconnectControllersLocked();
            IsConnected = false;
            StatusMessage = "Emulacao pausada";
        }
    }

    public void Submit(in NormalizedGamepadState state)
    {
        lock (_sync)
        {
            if (!IsConnected) return;
            SubmitLocked(state);
        }
    }

    public void ResetNeutral()
    {
        Submit(NormalizedGamepadState.Neutral);
    }

    private void SubmitLocked(in NormalizedGamepadState s)
    {
        if (_mode == VirtualEmulationMode.DualShock4 && _ds4 != null)
        {
            _ds4.SetButtonState(DualShock4Button.Cross, s.Cross);
            _ds4.SetButtonState(DualShock4Button.Circle, s.Circle);
            _ds4.SetButtonState(DualShock4Button.Square, s.Square);
            _ds4.SetButtonState(DualShock4Button.Triangle, s.Triangle);
            _ds4.SetButtonState(DualShock4Button.ShoulderLeft, s.L1);
            _ds4.SetButtonState(DualShock4Button.ShoulderRight, s.R1);
            _ds4.SetButtonState(DualShock4Button.TriggerLeft, s.L2Digital);
            _ds4.SetButtonState(DualShock4Button.TriggerRight, s.R2Digital);
            _ds4.SetButtonState(DualShock4Button.Share, s.Share);
            _ds4.SetButtonState(DualShock4Button.Options, s.Options);
            _ds4.SetButtonState(DualShock4Button.ThumbLeft, s.L3);
            _ds4.SetButtonState(DualShock4Button.ThumbRight, s.R3);
            _ds4.SetButtonState(DualShock4SpecialButton.Ps, s.Ps);
            _ds4.SetButtonState(DualShock4SpecialButton.Touchpad, s.Touchpad);

            _ds4.SetDPadDirection(MapDs4Dpad(s.ToDpadByte()));
            _ds4.SetAxisValue(DualShock4Axis.LeftThumbX, NormalizedGamepadState.AxisFloatToByte(s.Lx));
            _ds4.SetAxisValue(DualShock4Axis.LeftThumbY, NormalizedGamepadState.AxisFloatToByte(s.Ly));
            _ds4.SetAxisValue(DualShock4Axis.RightThumbX, NormalizedGamepadState.AxisFloatToByte(s.Rx));
            _ds4.SetAxisValue(DualShock4Axis.RightThumbY, NormalizedGamepadState.AxisFloatToByte(s.Ry));
            _ds4.SetSliderValue(DualShock4Slider.LeftTrigger, s.L2Analog);
            _ds4.SetSliderValue(DualShock4Slider.RightTrigger, s.R2Analog);
            _ds4.SubmitReport();
        }
        else if (_mode == VirtualEmulationMode.Xbox360 && _xbox != null)
        {
            _xbox.SetButtonState(Xbox360Button.A, s.Cross);
            _xbox.SetButtonState(Xbox360Button.B, s.Circle);
            _xbox.SetButtonState(Xbox360Button.X, s.Square);
            _xbox.SetButtonState(Xbox360Button.Y, s.Triangle);
            _xbox.SetButtonState(Xbox360Button.LeftShoulder, s.L1);
            _xbox.SetButtonState(Xbox360Button.RightShoulder, s.R1);
            _xbox.SetButtonState(Xbox360Button.Back, s.Share);
            _xbox.SetButtonState(Xbox360Button.Start, s.Options);
            _xbox.SetButtonState(Xbox360Button.LeftThumb, s.L3);
            _xbox.SetButtonState(Xbox360Button.RightThumb, s.R3);
            _xbox.SetButtonState(Xbox360Button.Guide, s.Ps);

            _xbox.SetButtonState(Xbox360Button.Up, s.DpadUp);
            _xbox.SetButtonState(Xbox360Button.Right, s.DpadRight);
            _xbox.SetButtonState(Xbox360Button.Down, s.DpadDown);
            _xbox.SetButtonState(Xbox360Button.Left, s.DpadLeft);

            _xbox.SetAxisValue(Xbox360Axis.LeftThumbX, NormalizedGamepadState.AxisFloatToXboxShort(s.Lx, invert: false));
            _xbox.SetAxisValue(Xbox360Axis.LeftThumbY, NormalizedGamepadState.AxisFloatToXboxShort(s.Ly, invert: true));
            _xbox.SetAxisValue(Xbox360Axis.RightThumbX, NormalizedGamepadState.AxisFloatToXboxShort(s.Rx, invert: false));
            _xbox.SetAxisValue(Xbox360Axis.RightThumbY, NormalizedGamepadState.AxisFloatToXboxShort(s.Ry, invert: true));
            _xbox.SetSliderValue(Xbox360Slider.LeftTrigger, s.L2Analog);
            _xbox.SetSliderValue(Xbox360Slider.RightTrigger, s.R2Analog);
            _xbox.SubmitReport();
        }
    }

    private static DualShock4DPadDirection MapDs4Dpad(byte dpad) => dpad switch
    {
        0 => DualShock4DPadDirection.North,
        1 => DualShock4DPadDirection.Northeast,
        2 => DualShock4DPadDirection.East,
        3 => DualShock4DPadDirection.Southeast,
        4 => DualShock4DPadDirection.South,
        5 => DualShock4DPadDirection.Southwest,
        6 => DualShock4DPadDirection.West,
        7 => DualShock4DPadDirection.Northwest,
        _ => DualShock4DPadDirection.None
    };

    private void DisconnectControllersLocked()
    {
        if (_ds4 != null)
        {
            try { _ds4.Disconnect(); } catch { }
            _ds4 = null;
        }
        if (_xbox != null)
        {
            try { _xbox.Disconnect(); } catch { }
            _xbox = null;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            DisconnectControllersLocked();
            IsConnected = false;
            try { _client?.Dispose(); } catch { }
            _client = null;
        }
    }
}
