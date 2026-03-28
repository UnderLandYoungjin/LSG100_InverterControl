using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using LSG100_InverterControl.Models;
using LSG100_InverterControl.Services;

namespace LSG100_InverterControl.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly ModbusRtuService _modbus;
        private readonly DispatcherTimer _monitorTimer;
        private bool _disposed;

        public MainViewModel()
        {
            _modbus = new ModbusRtuService();
            _modbus.LogReceived += OnLogReceived;

            _monitorTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _monitorTimer.Tick += MonitorTimer_Tick;

            ConnectCommand = new RelayCommand(ExecuteConnect, () => !IsConnected);
            DisconnectCommand = new RelayCommand(ExecuteDisconnect, () => IsConnected);
            RunForwardCommand = new RelayCommand(ExecuteRunForward, () => IsConnected);
            RunReverseCommand = new RelayCommand(ExecuteRunReverse, () => IsConnected);
            StopCommand = new RelayCommand(ExecuteStop, () => IsConnected);
            SetFrequencyCommand = new RelayCommand(ExecuteSetFrequency, () => IsConnected);
            ClearLogCommand = new RelayCommand(() => LogMessages.Clear());

            RefreshPorts();
            SelectedBaudRate = 9600;
            SlaveId = 1;
            TargetFrequency = 30.0;
        }

        #region 연결 설정 프로퍼티

        private string[] _availablePorts = Array.Empty<string>();
        public string[] AvailablePorts { get => _availablePorts; set => SetField(ref _availablePorts, value); }

        private string? _selectedPort;
        public string? SelectedPort { get => _selectedPort; set => SetField(ref _selectedPort, value); }

        private int _selectedBaudRate;
        public int SelectedBaudRate { get => _selectedBaudRate; set => SetField(ref _selectedBaudRate, value); }

        public int[] BaudRates { get; } = { 4800, 9600, 19200, 38400, 115200 };

        private byte _slaveId;
        public byte SlaveId { get => _slaveId; set => SetField(ref _slaveId, value); }

        private bool _isConnected;
        public bool IsConnected
        {
            get => _isConnected;
            set { if (SetField(ref _isConnected, value)) { OnPropertyChanged(nameof(ConnectionStatusText)); } }
        }

        public string ConnectionStatusText => IsConnected ? "연결됨" : "미연결";

        #endregion

        #region 모니터링 프로퍼티

        private double _outputFrequency;
        public double OutputFrequency { get => _outputFrequency; set => SetField(ref _outputFrequency, value); }

        private double _outputCurrent;
        public double OutputCurrent { get => _outputCurrent; set => SetField(ref _outputCurrent, value); }

        private double _targetFrequency;
        public double TargetFrequency
        {
            get => _targetFrequency;
            set => SetField(ref _targetFrequency, Math.Clamp(value, 0.0, 60.0));
        }

        private InverterState _currentState = InverterState.Disconnected;
        public InverterState CurrentState
        {
            get => _currentState;
            set { if (SetField(ref _currentState, value)) { OnPropertyChanged(nameof(StateDisplayText)); OnPropertyChanged(nameof(IsRunning)); } }
        }

        public string StateDisplayText => CurrentState switch
        {
            InverterState.Disconnected => "미연결",
            InverterState.Stopped => "정 지",
            InverterState.RunningForward => "정방향",
            InverterState.RunningReverse => "역방향",
            InverterState.Error => "이 상",
            _ => "알 수 없음"
        };

        public bool IsRunning => CurrentState is InverterState.RunningForward or InverterState.RunningReverse;

        #endregion

        public ObservableCollection<string> LogMessages { get; } = new();

        public RelayCommand ConnectCommand { get; }
        public RelayCommand DisconnectCommand { get; }
        public RelayCommand RunForwardCommand { get; }
        public RelayCommand RunReverseCommand { get; }
        public RelayCommand StopCommand { get; }
        public RelayCommand SetFrequencyCommand { get; }
        public RelayCommand ClearLogCommand { get; }

        private void ExecuteConnect()
        {
            if (string.IsNullOrEmpty(SelectedPort)) { AddLog("COM 포트를 선택하세요."); return; }
            bool ok = _modbus.Connect(SelectedPort, SelectedBaudRate);
            IsConnected = ok;
            if (ok) { CurrentState = InverterState.Stopped; _monitorTimer.Start(); AddLog($"인버터 연결 성공 - {SelectedPort} / {SelectedBaudRate}bps / ID={SlaveId}"); }
            else CurrentState = InverterState.Disconnected;
        }

        private void ExecuteDisconnect()
        {
            _monitorTimer.Stop();
            _modbus.WriteSingleRegister(SlaveId, InverterRegisters.REG_CMD, InverterRegisters.CMD_STOP);
            _modbus.Disconnect();
            IsConnected = false; CurrentState = InverterState.Disconnected;
            OutputFrequency = 0; OutputCurrent = 0;
            AddLog("인버터 연결 해제 (STOP 전송 후 종료)");
        }

        private void ExecuteRunForward()
        {
            AddLog("[정방향 RUN]");
            if (_modbus.WriteSingleRegister(SlaveId, InverterRegisters.REG_CMD, InverterRegisters.CMD_FWD))
                CurrentState = InverterState.RunningForward;
        }

        private void ExecuteRunReverse()
        {
            AddLog("[역방향 RUN]");
            if (_modbus.WriteSingleRegister(SlaveId, InverterRegisters.REG_CMD, InverterRegisters.CMD_REV))
                CurrentState = InverterState.RunningReverse;
        }

        private void ExecuteStop()
        {
            AddLog("[STOP]");
            if (_modbus.WriteSingleRegister(SlaveId, InverterRegisters.REG_CMD, InverterRegisters.CMD_STOP))
                CurrentState = InverterState.Stopped;
        }

        private void ExecuteSetFrequency()
        {
            ushort rawValue = (ushort)(TargetFrequency * 100);
            AddLog($"[주파수 설정] {TargetFrequency:F2} Hz (raw={rawValue})");
            _modbus.WriteSingleRegister(SlaveId, InverterRegisters.REG_FREQ_SET, rawValue);
        }

        private void MonitorTimer_Tick(object? sender, EventArgs e)
        {
            if (!IsConnected) return;
            try
            {
                // 출력 주파수 (0x0009, 0.01Hz 단위)
                var freqData = _modbus.ReadHoldingRegisters(SlaveId, InverterRegisters.REG_FREQ_OUT, 1);
                if (freqData is { Length: > 0 }) OutputFrequency = freqData[0] / 100.0;

                // 출력 전류 (0x000A, 0.01A 단위)
                var currData = _modbus.ReadHoldingRegisters(SlaveId, InverterRegisters.REG_CURR_OUT, 1);
                if (currData is { Length: > 0 }) OutputCurrent = currData[0] / 1000.0;
            }
            catch (Exception ex) { AddLog($"[모니터링 오류] {ex.Message}"); }
        }

        public void RefreshPorts()
        {
            AvailablePorts = ModbusRtuService.GetAvailablePorts();
            if (AvailablePorts.Length > 0 && SelectedPort == null) SelectedPort = AvailablePorts[0];
        }

        private void OnLogReceived(string message)
        {
            Application.Current?.Dispatcher.Invoke(() =>
            { LogMessages.Add(message); while (LogMessages.Count > 500) LogMessages.RemoveAt(0); });
        }

        private void AddLog(string msg) => OnLogReceived($"[{DateTime.Now:HH:mm:ss.fff}] {msg}");

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? n = null)
        { if (Equals(field, value)) return false; field = value; OnPropertyChanged(n); return true; }

        public void Dispose()
        { if (!_disposed) { _monitorTimer.Stop(); _modbus.Dispose(); _disposed = true; } GC.SuppressFinalize(this); }
    }
}