using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using SharpDX.DirectInput;

namespace DualShockCompat;

public sealed class MainForm : Form
{
    private readonly PhysicalInputService _physical = new();
    private readonly VirtualControllerService _virtual = new();
    private readonly HashSet<Guid> _excludedVirtualGuids = new();
    private readonly List<PhysicalDeviceInfo> _devices = new();

    private ControllerProfile _activeProfile = PresetLibrary.CreatePreset(PresetLibrary.PresetNames[0]);
    private NormalizedGamepadState _latestState = NormalizedGamepadState.Neutral;
    private volatile JoystickState? _latestRaw;

    private readonly Label _lblDriverStatus;
    private readonly Label _lblPhysicalStatus;
    private readonly Label _lblVirtualStatus;
    private readonly Label _lblRawMonitor;

    private readonly ComboBox _cbDevices;
    private readonly ComboBox _cbPresets;
    private readonly Button _btnRefreshDevices;
    private readonly Button _btnToggleEmulation;
    private readonly Button _btnApplyPreset;
    private readonly Button _btnDownloadViGEm;
    private readonly Button _btnDownloadHidHide;

    private readonly RadioButton _rbDs4;
    private readonly RadioButton _rbXbox;
    private readonly TrackBar _tbDeadzone;
    private readonly Label _lblDeadzoneValue;
    private readonly CheckBox _chkInvertLY;
    private readonly CheckBox _chkInvertRY;
    private readonly CheckBox _chkMinToTray;

    private readonly ListView _lvMappings;
    private readonly Button _btnStartWizard;
    private readonly Button _btnRemapSelected;
    private readonly Button _btnInvertSelected;
    private readonly Button _btnClearSelected;
    private readonly Button _btnSaveProfile;

    private readonly Panel _wizardBanner;
    private readonly Label _lblWizardTitle;
    private readonly Label _lblWizardPrompt;
    private readonly Button _btnWizardSkip;
    private readonly Button _btnWizardCancel;

    private readonly DualShockPreviewPanel _previewPanel;
    private readonly System.Windows.Forms.Timer _uiTimer;
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _appIcon;

    // Interactive mapping / wizard state
    private bool _isCapturing;
    private bool _isWizardSequence;
    private int _wizardIndex;
    private InputBaseline? _captureBaseline;
    private TargetControl _captureTarget;
    private long _ignoreCaptureUntilTick;

    public MainForm()
    {
        Text = "DualShock Compat - Adaptador DualShock 4 / Xbox 360 para Controles Genericos";
        ClientSize = new Size(980, 700);
        MinimumSize = new Size(900, 640);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.FromArgb(240, 244, 250);
        Font = new Font("Segoe UI", 9.5f);

        _appIcon = CreateGeneratedIcon();
        Icon = _appIcon;

        // 1. Header Panel
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = Color.FromArgb(20, 25, 36),
            Padding = new Padding(16, 10, 16, 10)
        };
        var lblTitle = new Label
        {
            Text = "DualShock Compat",
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(16, 9)
        };
        var lblSub = new Label
        {
            Text = "Converte controles genericos Bluetooth/USB em PlayStation DualShock 4 ou Xbox 360 (Steam e fora da Steam)",
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(156, 170, 194),
            AutoSize = true,
            Location = new Point(17, 40)
        };

        _btnDownloadViGEm = MakeButton("Baixar ViGEmBus", Color.FromArgb(0, 120, 255), 140, 34);
        _btnDownloadViGEm.Location = new Point(666, 18);
        _btnDownloadViGEm.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnDownloadViGEm.Click += (_, _) => OpenUrl("https://github.com/nefarius/ViGEmBus/releases/latest");

        _btnDownloadHidHide = MakeButton("HidHide (Anti-Duplicado)", Color.FromArgb(40, 50, 70), 165, 34);
        _btnDownloadHidHide.Location = new Point(814, 18);
        _btnDownloadHidHide.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnDownloadHidHide.Click += (_, _) => OpenUrl("https://github.com/nefarius/HidHide/releases/latest");

        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSub);
        header.Controls.Add(_btnDownloadViGEm);
        header.Controls.Add(_btnDownloadHidHide);

        // 2. Top Control & Config Area
        var topCard = new Panel
        {
            Location = new Point(14, 80),
            Size = new Size(952, 166),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.FromArgb(20, 25, 36)
        };

        var lblDev = new Label { Text = "Controle Fisico (Bluetooth / USB):", Location = new Point(14, 14), AutoSize = true, ForeColor = Color.FromArgb(175, 190, 215) };
        _cbDevices = new ComboBox
        {
            Location = new Point(220, 10),
            Size = new Size(390, 26),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Color.FromArgb(28, 35, 50),
            ForeColor = Color.White
        };
        _cbDevices.SelectedIndexChanged += (_, _) => OnSelectedDeviceChanged();

        _btnRefreshDevices = MakeButton("Atualizar", Color.FromArgb(42, 52, 72), 100, 27);
        _btnRefreshDevices.Location = new Point(620, 10);
        _btnRefreshDevices.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnRefreshDevices.Click += (_, _) => RefreshPhysicalDevices();

        _btnToggleEmulation = MakeButton("Emulacao: Ativa", Color.FromArgb(16, 134, 68), 205, 27);
        _btnToggleEmulation.Location = new Point(730, 10);
        _btnToggleEmulation.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnToggleEmulation.Click += (_, _) => ToggleEmulation();

        var lblMode = new Label { Text = "Compatibilidade Virtual:", Location = new Point(14, 48), AutoSize = true, ForeColor = Color.FromArgb(175, 190, 215) };
        _rbDs4 = new RadioButton
        {
            Text = "PlayStation DualShock 4 (Steam / Jogos PlayStation)",
            Location = new Point(220, 46),
            AutoSize = true,
            Checked = true,
            ForeColor = Color.White
        };
        _rbXbox = new RadioButton
        {
            Text = "Xbox 360 / XInput (Jogos fora da Steam)",
            Location = new Point(570, 46),
            AutoSize = true,
            ForeColor = Color.White
        };
        _rbDs4.CheckedChanged += (_, _) =>
        {
            if (_rbDs4.Checked) SwitchVirtualMode(VirtualEmulationMode.DualShock4);
        };
        _rbXbox.CheckedChanged += (_, _) =>
        {
            if (_rbXbox.Checked) SwitchVirtualMode(VirtualEmulationMode.Xbox360);
        };

        var lblPreset = new Label { Text = "Layout / Preset Rapido:", Location = new Point(14, 80), AutoSize = true, ForeColor = Color.FromArgb(175, 190, 215) };
        _cbPresets = new ComboBox
        {
            Location = new Point(220, 76),
            Width = 390,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Color.FromArgb(28, 35, 50),
            ForeColor = Color.White
        };
        _cbPresets.Items.AddRange(PresetLibrary.PresetNames.Cast<object>().ToArray());
        _cbPresets.SelectedIndex = 0;

        _btnApplyPreset = MakeButton("Aplicar Preset", Color.FromArgb(0, 120, 255), 140, 27);
        _btnApplyPreset.Location = new Point(620, 76);
        _btnApplyPreset.Click += (_, _) => ApplySelectedPreset();

        _chkMinToTray = new CheckBox
        {
            Text = "Minimizar para bandeja",
            Location = new Point(772, 79),
            AutoSize = true,
            ForeColor = Color.FromArgb(195, 208, 228)
        };

        var lblDz = new Label { Text = "Zona Morta Analogicos:", Location = new Point(14, 114), AutoSize = true, ForeColor = Color.FromArgb(175, 190, 215) };
        _tbDeadzone = new TrackBar
        {
            Location = new Point(214, 108),
            Size = new Size(165, 32),
            Minimum = 0,
            Maximum = 35,
            Value = 8,
            TickFrequency = 5
        };
        _lblDeadzoneValue = new Label { Text = "8%", Location = new Point(384, 114), AutoSize = true, ForeColor = Color.White };
        _tbDeadzone.ValueChanged += (_, _) =>
        {
            _activeProfile.StickDeadzonePercent = _tbDeadzone.Value;
            _lblDeadzoneValue.Text = $"{_tbDeadzone.Value}%";
        };

        _chkInvertLY = new CheckBox { Text = "Inverter Y Esq.", Location = new Point(445, 113), AutoSize = true, ForeColor = Color.FromArgb(215, 225, 240) };
        _chkInvertRY = new CheckBox { Text = "Inverter Y Dir.", Location = new Point(565, 113), AutoSize = true, ForeColor = Color.FromArgb(215, 225, 240) };
        _chkInvertLY.CheckedChanged += (_, _) => _activeProfile.InvertLeftY = _chkInvertLY.Checked;
        _chkInvertRY.CheckedChanged += (_, _) => _activeProfile.InvertRightY = _chkInvertRY.Checked;

        _lblDriverStatus = new Label
        {
            Text = "Inicializando ViGEmBus...",
            Location = new Point(14, 141),
            Size = new Size(310, 20),
            ForeColor = Color.FromArgb(130, 220, 175),
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
        };
        _lblPhysicalStatus = new Label
        {
            Text = "Aguardando controle...",
            Location = new Point(330, 141),
            Size = new Size(300, 20),
            ForeColor = Color.FromArgb(145, 205, 255),
            Font = new Font("Segoe UI", 8.8f)
        };
        _lblVirtualStatus = new Label
        {
            Text = "",
            Location = new Point(636, 141),
            Size = new Size(305, 20),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Color.FromArgb(185, 200, 222),
            Font = new Font("Segoe UI", 8.8f)
        };

        topCard.Controls.Add(lblDev);
        topCard.Controls.Add(_cbDevices);
        topCard.Controls.Add(_btnRefreshDevices);
        topCard.Controls.Add(_btnToggleEmulation);
        topCard.Controls.Add(lblMode);
        topCard.Controls.Add(_rbDs4);
        topCard.Controls.Add(_rbXbox);
        topCard.Controls.Add(lblPreset);
        topCard.Controls.Add(_cbPresets);
        topCard.Controls.Add(_btnApplyPreset);
        topCard.Controls.Add(_chkMinToTray);
        topCard.Controls.Add(lblDz);
        topCard.Controls.Add(_tbDeadzone);
        topCard.Controls.Add(_lblDeadzoneValue);
        topCard.Controls.Add(_chkInvertLY);
        topCard.Controls.Add(_chkInvertRY);
        topCard.Controls.Add(_lblDriverStatus);
        topCard.Controls.Add(_lblPhysicalStatus);
        topCard.Controls.Add(_lblVirtualStatus);

        // 3. Left Panel: Mapping Table + Guided Wizard
        var leftPanel = new Panel
        {
            Location = new Point(14, 256),
            Size = new Size(468, 430),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left,
            BackColor = Color.FromArgb(20, 25, 36)
        };

        _btnStartWizard = MakeButton("Mapear Controle Passo a Passo (Recomendado)", Color.FromArgb(0, 120, 255), 444, 34);
        _btnStartWizard.Location = new Point(12, 10);
        _btnStartWizard.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _btnStartWizard.Click += (_, _) => StartWizard();

        _wizardBanner = new Panel
        {
            Location = new Point(12, 50),
            Size = new Size(444, 72),
            BackColor = Color.FromArgb(18, 42, 74),
            Visible = false
        };
        _lblWizardTitle = new Label
        {
            Location = new Point(10, 6),
            Size = new Size(275, 20),
            ForeColor = Color.FromArgb(120, 210, 255),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        _lblWizardPrompt = new Label
        {
            Location = new Point(10, 28),
            Size = new Size(275, 38),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9f)
        };
        _btnWizardSkip = MakeButton("Pular", Color.FromArgb(52, 66, 92), 70, 28);
        _btnWizardSkip.Location = new Point(292, 22);
        _btnWizardSkip.Click += (_, _) => SkipWizardStep();

        _btnWizardCancel = MakeButton("Cancelar", Color.FromArgb(145, 44, 58), 76, 28);
        _btnWizardCancel.Location = new Point(366, 22);
        _btnWizardCancel.Click += (_, _) => StopCapture();

        _wizardBanner.Controls.Add(_lblWizardTitle);
        _wizardBanner.Controls.Add(_lblWizardPrompt);
        _wizardBanner.Controls.Add(_btnWizardSkip);
        _wizardBanner.Controls.Add(_btnWizardCancel);

        _lvMappings = new ListView
        {
            Location = new Point(12, 50),
            Size = new Size(444, 330),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false,
            BackColor = Color.FromArgb(15, 19, 28),
            ForeColor = Color.White
        };
        _lvMappings.Columns.Add("Funcao DualShock", 205);
        _lvMappings.Columns.Add("Entrada no Controle Generico", 220);
        _lvMappings.DoubleClick += (_, _) => RemapSelectedControl();

        _btnRemapSelected = MakeButton("Mapear Selecionado", Color.FromArgb(42, 52, 72), 134, 30);
        _btnRemapSelected.Location = new Point(12, 390);
        _btnRemapSelected.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        _btnRemapSelected.Click += (_, _) => RemapSelectedControl();

        _btnInvertSelected = MakeButton("Inverter Eixo", Color.FromArgb(42, 52, 72), 98, 30);
        _btnInvertSelected.Location = new Point(152, 390);
        _btnInvertSelected.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        _btnInvertSelected.Click += (_, _) => InvertSelectedAxis();

        _btnClearSelected = MakeButton("Limpar", Color.FromArgb(95, 38, 48), 72, 30);
        _btnClearSelected.Location = new Point(256, 390);
        _btnClearSelected.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        _btnClearSelected.Click += (_, _) => ClearSelectedMapping();

        _btnSaveProfile = MakeButton("Salvar Perfil", Color.FromArgb(16, 134, 68), 120, 30);
        _btnSaveProfile.Location = new Point(336, 390);
        _btnSaveProfile.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        _btnSaveProfile.Click += (_, _) => SaveCurrentProfile(showToast: true);

        leftPanel.Controls.Add(_btnStartWizard);
        leftPanel.Controls.Add(_wizardBanner);
        leftPanel.Controls.Add(_lvMappings);
        leftPanel.Controls.Add(_btnRemapSelected);
        leftPanel.Controls.Add(_btnInvertSelected);
        leftPanel.Controls.Add(_btnClearSelected);
        leftPanel.Controls.Add(_btnSaveProfile);

        // 4. Right Panel: Live Visual Preview + Raw Diagnostics
        var rightPanel = new Panel
        {
            Location = new Point(492, 256),
            Size = new Size(474, 430),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.FromArgb(20, 25, 36)
        };
        var lblPreviewHead = new Label
        {
            Text = "Resposta em Tempo Real (Controle Virtual PlayStation / Xbox)",
            Location = new Point(14, 12),
            AutoSize = true,
            ForeColor = Color.FromArgb(180, 198, 224),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        _previewPanel = new DualShockPreviewPanel
        {
            Location = new Point(14, 40),
            Size = new Size(446, 336),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        _lblRawMonitor = new Label
        {
            Text = "Entrada bruta: conecte e pressione um botao no seu controle generico...",
            Location = new Point(14, 384),
            Size = new Size(446, 38),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Color.FromArgb(140, 200, 255),
            Font = new Font("Consolas", 8.5f)
        };
        rightPanel.Controls.Add(lblPreviewHead);
        rightPanel.Controls.Add(_previewPanel);
        rightPanel.Controls.Add(_lblRawMonitor);

        Controls.Add(header);
        Controls.Add(topCard);
        Controls.Add(leftPanel);
        Controls.Add(rightPanel);

        // System Tray
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("Abrir DualShock Compat", null, (_, _) => RestoreFromTray());
        trayMenu.Items.Add("Modo DualShock 4 (Steam)", null, (_, _) => _rbDs4.Checked = true);
        trayMenu.Items.Add("Modo Xbox 360 (Fora da Steam)", null, (_, _) => _rbXbox.Checked = true);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Sair", null, (_, _) => Close());

        _trayIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "DualShock Compat",
            ContextMenuStrip = trayMenu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();

        _physical.RawStateUpdated += OnRawStateUpdated;
        _physical.StatusChanged += msg => BeginInvoke(() => _lblPhysicalStatus.Text = msg);

        _uiTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _uiTimer.Tick += (_, _) => OnUiTick();
        _uiTimer.Start();

        PopulateMappingTable();

        Shown += async (_, _) =>
        {
            await ConnectVirtualAndExcludeAsync(VirtualEmulationMode.DualShock4);
            RefreshPhysicalDevices();
        };

        Resize += (_, _) =>
        {
            if (WindowState == FormWindowState.Minimized && _chkMinToTray.Checked)
            {
                Hide();
            }
        };
    }

    private void OnRawStateUpdated(JoystickState raw)
    {
        _latestRaw = raw;
        if (_isCapturing && _captureBaseline != null && Environment.TickCount64 >= _ignoreCaptureUntilTick)
        {
            var detected = PhysicalInputService.DetectChangedInput(raw, _captureBaseline, _captureTarget);
            if (detected != null)
            {
                BeginInvoke(() => OnInputCaptured(detected));
            }
        }

        var normalized = PhysicalInputService.EvaluateState(raw, _activeProfile);
        _latestState = normalized;
        _virtual.Submit(normalized);
    }

    private void OnUiTick()
    {
        _previewPanel.UpdateState(_latestState, _virtual.Mode);
        var raw = _latestRaw;
        if (raw != null)
        {
            _lblRawMonitor.Text = PhysicalInputService.FormatRawDiagnostics(raw);
        }
    }

    private async Task ConnectVirtualAndExcludeAsync(VirtualEmulationMode mode)
    {
        var before = _physical.GetAttachedDeviceGuids();
        bool ok = _virtual.Connect(mode);
        UpdateDriverUi(ok);
        if (!ok) return;

        await Task.Delay(350);
        var after = _physical.GetAttachedDeviceGuids();
        foreach (Guid g in after)
        {
            if (!before.Contains(g))
            {
                _excludedVirtualGuids.Add(g);
            }
        }
    }

    private void UpdateDriverUi(bool ok)
    {
        _lblDriverStatus.Text = ok ? "ViGEmBus OK" : "ViGEmBus nao instalado";
        _lblDriverStatus.ForeColor = ok ? Color.FromArgb(46, 204, 113) : Color.FromArgb(255, 92, 108);
        _lblVirtualStatus.Text = _virtual.StatusMessage;
        _btnToggleEmulation.Text = _virtual.IsConnected ? "Emulacao: Ativa" : "Emulacao: Pausada";
        _btnToggleEmulation.BackColor = _virtual.IsConnected ? Color.FromArgb(16, 134, 68) : Color.FromArgb(110, 50, 58);
    }

    private void RefreshPhysicalDevices()
    {
        string? prevKey = _physical.ActiveDevice?.DeviceKey;
        _devices.Clear();
        _devices.AddRange(_physical.ListPhysicalControllers(_excludedVirtualGuids));

        _cbDevices.BeginUpdate();
        _cbDevices.Items.Clear();
        if (_devices.Count == 0)
        {
            _cbDevices.Items.Add("Nenhum controle Bluetooth/USB detectado (clique Atualizar)");
            _cbDevices.SelectedIndex = 0;
            _physical.StopListening();
            _lblPhysicalStatus.Text = "Conecte seu controle Bluetooth no Windows e clique Atualizar";
        }
        else
        {
            foreach (var d in _devices)
            {
                _cbDevices.Items.Add(d.Name);
            }
            int idx = prevKey != null ? _devices.FindIndex(d => d.DeviceKey == prevKey) : 0;
            _cbDevices.SelectedIndex = idx >= 0 ? idx : 0;
        }
        _cbDevices.EndUpdate();
    }

    private void OnSelectedDeviceChanged()
    {
        int idx = _cbDevices.SelectedIndex;
        if (idx < 0 || idx >= _devices.Count) return;

        var dev = _devices[idx];
        var saved = PresetLibrary.GetProfileForDevice(dev.DeviceKey);
        if (saved != null)
        {
            _activeProfile = saved;
        }
        else
        {
            string preset = PresetLibrary.PresetNames[_cbPresets.SelectedIndex >= 0 ? _cbPresets.SelectedIndex : 0];
            _activeProfile = PresetLibrary.CreatePreset(preset, dev.DeviceKey);
        }
        SyncControlsFromProfile();
        _physical.StartListening(dev, Handle);
    }

    private void SyncControlsFromProfile()
    {
        _tbDeadzone.Value = Math.Clamp(_activeProfile.StickDeadzonePercent, 0, 35);
        _lblDeadzoneValue.Text = $"{_tbDeadzone.Value}%";
        _chkInvertLY.Checked = _activeProfile.InvertLeftY;
        _chkInvertRY.Checked = _activeProfile.InvertRightY;

        if (_activeProfile.EmulationMode == VirtualEmulationMode.DualShock4 && !_rbDs4.Checked)
        {
            _rbDs4.Checked = true;
        }
        else if (_activeProfile.EmulationMode == VirtualEmulationMode.Xbox360 && !_rbXbox.Checked)
        {
            _rbXbox.Checked = true;
        }
        PopulateMappingTable();
    }

    private async void SwitchVirtualMode(VirtualEmulationMode mode)
    {
        _activeProfile.EmulationMode = mode;
        if (_virtual.IsConnected)
        {
            await ConnectVirtualAndExcludeAsync(mode);
            RefreshPhysicalDevices();
        }
    }

    private async void ToggleEmulation()
    {
        if (_virtual.IsConnected)
        {
            _virtual.Disconnect();
            UpdateDriverUi(_virtual.IsDriverReady);
        }
        else
        {
            await ConnectVirtualAndExcludeAsync(_activeProfile.EmulationMode);
            RefreshPhysicalDevices();
        }
    }

    private void ApplySelectedPreset()
    {
        string presetName = _cbPresets.SelectedItem?.ToString() ?? PresetLibrary.PresetNames[0];
        string devKey = _physical.ActiveDevice?.DeviceKey ?? _activeProfile.DeviceKey;
        var mode = _activeProfile.EmulationMode;
        _activeProfile = PresetLibrary.CreatePreset(presetName, devKey);
        _activeProfile.EmulationMode = mode;
        SyncControlsFromProfile();
        PresetLibrary.SaveProfile(_activeProfile);
    }

    private void PopulateMappingTable()
    {
        _lvMappings.BeginUpdate();
        _lvMappings.Items.Clear();
        foreach (TargetControl tc in ControlMetadata.AllControls)
        {
            var binding = _activeProfile.GetBinding(tc);
            var item = new ListViewItem(ControlMetadata.GetDisplayName(tc)) { Tag = tc };
            item.SubItems.Add(binding.ToDisplayString());
            _lvMappings.Items.Add(item);
        }
        _lvMappings.EndUpdate();
    }

    private TargetControl? GetSelectedTarget() =>
        _lvMappings.SelectedItems.Count > 0 && _lvMappings.SelectedItems[0].Tag is TargetControl tc ? tc : null;

    private void StartWizard()
    {
        if (_latestRaw == null)
        {
            MessageBox.Show(this, "Conecte e selecione seu controle generico primeiro.", "DualShock Compat");
            return;
        }
        _isWizardSequence = true;
        _wizardIndex = 0;
        BeginStepCapture(ControlMetadata.AllControls[_wizardIndex]);
    }

    private void RemapSelectedControl()
    {
        var target = GetSelectedTarget();
        if (target == null)
        {
            MessageBox.Show(this, "Selecione uma linha na lista de botoes primeiro.", "DualShock Compat");
            return;
        }
        if (_latestRaw == null)
        {
            MessageBox.Show(this, "Conecte seu controle generico antes de mapear.", "DualShock Compat");
            return;
        }
        _isWizardSequence = false;
        BeginStepCapture(target.Value);
    }

    private void BeginStepCapture(TargetControl target)
    {
        var raw = _latestRaw;
        if (raw == null) return;

        _captureTarget = target;
        _captureBaseline = PhysicalInputService.CaptureBaseline(raw);
        _isCapturing = true;
        _ignoreCaptureUntilTick = Environment.TickCount64 + 260;

        _wizardBanner.Visible = true;
        _lvMappings.Location = new Point(12, 128);
        _lvMappings.Height = Math.Max(140, _btnRemapSelected.Top - 138);

        _lblWizardTitle.Text = _isWizardSequence
            ? $"Passo {_wizardIndex + 1}/{ControlMetadata.AllControls.Length}: {ControlMetadata.GetDisplayName(target)}"
            : $"Mapeando: {ControlMetadata.GetDisplayName(target)}";
        _lblWizardPrompt.Text = ControlMetadata.GetWizardPrompt(target);
        _btnWizardSkip.Visible = _isWizardSequence;
    }

    private void OnInputCaptured(InputBinding binding)
    {
        if (!_isCapturing) return;
        _activeProfile.SetBinding(_captureTarget, binding);
        PopulateMappingTable();

        if (_isWizardSequence)
        {
            _wizardIndex++;
            if (_wizardIndex < ControlMetadata.AllControls.Length)
            {
                BeginStepCapture(ControlMetadata.AllControls[_wizardIndex]);
                return;
            }
            StopCapture();
            SaveCurrentProfile(showToast: true);
        }
        else
        {
            StopCapture();
            SaveCurrentProfile(showToast: false);
        }
    }

    private void SkipWizardStep()
    {
        if (!_isCapturing || !_isWizardSequence) return;
        _wizardIndex++;
        if (_wizardIndex < ControlMetadata.AllControls.Length)
        {
            BeginStepCapture(ControlMetadata.AllControls[_wizardIndex]);
        }
        else
        {
            StopCapture();
            SaveCurrentProfile(showToast: true);
        }
    }

    private void StopCapture()
    {
        _isCapturing = false;
        _isWizardSequence = false;
        _captureBaseline = null;
        _wizardBanner.Visible = false;
        _lvMappings.Location = new Point(12, 50);
        _lvMappings.Height = Math.Max(160, _btnRemapSelected.Top - 60);
    }

    private void InvertSelectedAxis()
    {
        var target = GetSelectedTarget();
        if (target == null) return;
        var b = _activeProfile.GetBinding(target.Value);
        if (b.Kind == RawInputKind.AxisFull)
        {
            b.Invert = !b.Invert;
            _activeProfile.SetBinding(target.Value, b);
            PopulateMappingTable();
            SaveCurrentProfile(showToast: false);
        }
    }

    private void ClearSelectedMapping()
    {
        var target = GetSelectedTarget();
        if (target == null) return;
        _activeProfile.SetBinding(target.Value, new InputBinding());
        PopulateMappingTable();
    }

    private void SaveCurrentProfile(bool showToast)
    {
        if (!string.IsNullOrWhiteSpace(_physical.ActiveDevice?.DeviceKey))
        {
            _activeProfile.DeviceKey = _physical.ActiveDevice.DeviceKey;
        }
        PresetLibrary.SaveProfile(_activeProfile);
        if (showToast)
        {
            MessageBox.Show(this, "Perfil salvo automaticamente para este controle!", "DualShock Compat");
        }
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private static Button MakeButton(string text, Color bg, int w, int h)
    {
        var b = new Button
        {
            Text = text,
            Size = new Size(w, h),
            FlatStyle = FlatStyle.Flat,
            BackColor = bg,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch
        {
        }
    }

    private static Icon CreateGeneratedIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        using (var bg = new SolidBrush(Color.FromArgb(0, 120, 255)))
        {
            g.FillEllipse(bg, 1, 1, 30, 30);
        }
        using var pen = new Pen(Color.White, 2.2f);
        g.DrawEllipse(pen, 8, 9, 16, 14);
        g.DrawLine(pen, 12, 16, 20, 16);
        g.DrawLine(pen, 16, 12, 16, 20);
        return Icon.FromHandle(bmp.GetHicon());
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveCurrentProfile(showToast: false);
        _uiTimer.Stop();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _physical.Dispose();
        _virtual.Dispose();
        base.OnFormClosing(e);
    }

    private sealed class DualShockPreviewPanel : Panel
    {
        private NormalizedGamepadState _s = NormalizedGamepadState.Neutral;
        private VirtualEmulationMode _mode = VirtualEmulationMode.DualShock4;

        public DualShockPreviewPanel()
        {
            DoubleBuffered = true;
            BackColor = Color.FromArgb(14, 18, 28);
        }

        public void UpdateState(NormalizedGamepadState state, VirtualEmulationMode mode)
        {
            _s = state;
            _mode = mode;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            float cx = w * 0.5f;

            // Mode badge
            using (var badgeFont = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            using (var badgeBrush = new SolidBrush(Color.FromArgb(120, 210, 255)))
            {
                string modeLabel = _mode == VirtualEmulationMode.DualShock4
                    ? "SAIDA ATIVA: DualShock 4 (Steam / PlayStation)"
                    : "SAIDA ATIVA: Xbox 360 (XInput)";
                g.DrawString(modeLabel, badgeFont, badgeBrush, 12, 10);
            }

            // Analog triggers L2/R2 + L1/R1
            DrawTriggerBar(g, 20, 44, 150, 20, "L2", _s.L2Analog / 255f);
            DrawTriggerBar(g, w - 170, 44, 150, 20, "R2", _s.R2Analog / 255f);
            DrawPill(g, 20, 72, 72, 24, "L1", _s.L1);
            DrawPill(g, w - 92, 72, 72, 24, "R1", _s.R1);

            // Share / Touchpad / Options / PS
            DrawPill(g, cx - 108, 72, 54, 24, "SHARE", _s.Share);
            DrawPill(g, cx - 44, 68, 88, 38, "TOUCH", _s.Touchpad);
            DrawPill(g, cx + 54, 72, 58, 24, "OPT", _s.Options);
            DrawCircleBtn(g, cx, 198, 16, "PS", _s.Ps, Color.FromArgb(0, 140, 255));

            // D-Pad (Left)
            float dcx = cx - 125;
            float dcy = 148;
            DrawPill(g, dcx - 14, dcy - 40, 28, 26, "^", _s.DpadUp);
            DrawPill(g, dcx - 14, dcy + 14, 28, 26, "v", _s.DpadDown);
            DrawPill(g, dcx - 42, dcy - 13, 28, 26, "<", _s.DpadLeft);
            DrawPill(g, dcx + 14, dcy - 13, 28, 26, ">", _s.DpadRight);

            // Face Buttons (Right)
            float fcx = cx + 125;
            float fcy = 148;
            DrawCircleBtn(g, fcx, fcy - 30, 17, "T", _s.Triangle, Color.FromArgb(46, 204, 113));
            DrawCircleBtn(g, fcx + 30, fcy, 17, "O", _s.Circle, Color.FromArgb(255, 92, 108));
            DrawCircleBtn(g, fcx, fcy + 30, 17, "X", _s.Cross, Color.FromArgb(82, 165, 255));
            DrawCircleBtn(g, fcx - 30, fcy, 17, "Q", _s.Square, Color.FromArgb(216, 115, 255));

            // Dual Sticks
            DrawStick(g, cx - 72, 252, 42, _s.Lx, _s.Ly, _s.L3, "L3");
            DrawStick(g, cx + 72, 252, 42, _s.Rx, _s.Ry, _s.R3, "R3");
        }

        private static void DrawTriggerBar(Graphics g, float x, float y, float w, float h, string label, float val)
        {
            using var bg = new SolidBrush(Color.FromArgb(28, 36, 52));
            using var border = new Pen(Color.FromArgb(62, 78, 108));
            g.FillRectangle(bg, x, y, w, h);
            if (val > 0.01f)
            {
                using var fill = new SolidBrush(Color.FromArgb(0, 140, 255));
                g.FillRectangle(fill, x + 1, y + 1, (w - 2) * Math.Clamp(val, 0f, 1f), h - 2);
            }
            g.DrawRectangle(border, x, y, w, h);
            using var f = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            g.DrawString($"{label} {(int)(val * 100)}%", f, Brushes.White, x + 6, y + 2);
        }

        private static void DrawPill(Graphics g, float x, float y, float w, float h, string text, bool active)
        {
            using var bg = new SolidBrush(active ? Color.FromArgb(0, 140, 255) : Color.FromArgb(30, 38, 54));
            using var border = new Pen(active ? Color.White : Color.FromArgb(65, 82, 112));
            g.FillRectangle(bg, x, y, w, h);
            g.DrawRectangle(border, x, y, w, h);
            using var f = new Font("Segoe UI", 8f, FontStyle.Bold);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(text, f, Brushes.White, new RectangleF(x, y, w, h), sf);
        }

        private static void DrawCircleBtn(Graphics g, float cx, float cy, float r, string text, bool active, Color accent)
        {
            using var bg = new SolidBrush(active ? accent : Color.FromArgb(30, 38, 54));
            using var border = new Pen(active ? Color.White : accent, active ? 2.2f : 1.3f);
            g.FillEllipse(bg, cx - r, cy - r, r * 2, r * 2);
            g.DrawEllipse(border, cx - r, cy - r, r * 2, r * 2);
            using var f = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(text, f, Brushes.White, new RectangleF(cx - r, cy - r, r * 2, r * 2), sf);
        }

        private static void DrawStick(Graphics g, float cx, float cy, float r, float ax, float ay, bool clicked, string label)
        {
            using var well = new SolidBrush(Color.FromArgb(24, 30, 44));
            using var ring = new Pen(clicked ? Color.FromArgb(46, 204, 113) : Color.FromArgb(66, 84, 116), clicked ? 2.4f : 1.5f);
            g.FillEllipse(well, cx - r, cy - r, r * 2, r * 2);
            g.DrawEllipse(ring, cx - r, cy - r, r * 2, r * 2);

            float kx = cx + Math.Clamp(ax, -1f, 1f) * (r * 0.62f);
            float ky = cy + Math.Clamp(ay, -1f, 1f) * (r * 0.62f);
            float kr = 14f;
            using var knob = new SolidBrush(clicked ? Color.FromArgb(46, 204, 113) : Color.FromArgb(0, 130, 255));
            g.FillEllipse(knob, kx - kr, ky - kr, kr * 2, kr * 2);

            using var f = new Font("Segoe UI", 8f, FontStyle.Bold);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(label, f, Brushes.White, new RectangleF(kx - kr, ky - kr, kr * 2, kr * 2), sf);
        }
    }
}
