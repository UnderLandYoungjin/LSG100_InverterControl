namespace LSG100_InverterControl.Models
{
    /// <summary>
    /// LS G100 인버터 Modbus RTU 레지스터 맵 및 명령 상수
    /// </summary>
    public static class InverterRegisters
    {
        // ===== 쓰기 레지스터 =====
        public const ushort REG_FREQ_SET = 0x0004;   // 주파수 설정 (0.01Hz 단위)
        public const ushort REG_CMD = 0x0005;   // 운전 명령

        // ===== 읽기 레지스터 (모니터링) =====
        public const ushort REG_STATUS = 0x0008;   // 인버터 상태
        public const ushort REG_FREQ_OUT = 0x0009;   // 출력 주파수 (0.01Hz 단위)
        public const ushort REG_CURR_OUT = 0x000A;   // 출력 전류 (0.01A 단위)

        // ===== 운전 명령 비트값 =====
        public const ushort CMD_STOP = 0x0001;
        public const ushort CMD_FWD = 0x0002;
        public const ushort CMD_REV = 0x0004;
    }

    public enum InverterState
    {
        Disconnected,
        Stopped,
        RunningForward,
        RunningReverse,
        Error
    }
}