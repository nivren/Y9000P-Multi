// Kangarroar/Legion-Fan-Controller v3.1.1 Hardware/LegionEcWriter.cs (GPL v3)
// 2026-12-19 Restricted to two 9-point preset fan RPM arrays. No thermal or power limit changes.
using System;
using System.Linq;

namespace LegionFanController.Hardware
{
    /// <summary>
    /// EC write operations for fan control
    /// </summary>
    internal static class ECWriter
    {
        private const ushort EC_ADDR_PORT = 0x4E;
        private const ushort EC_DATA_PORT = 0x4F;

        private static void WriteECByte(ushort addr, byte value)
        {
            lock (typeof(ECWriter))
            {
                PawnIODriver.WriteIoPortByte(EC_ADDR_PORT, 0x2E);
                PawnIODriver.WriteIoPortByte(EC_DATA_PORT, 0x11);
                PawnIODriver.WriteIoPortByte(EC_ADDR_PORT, 0x2F);
                PawnIODriver.WriteIoPortByte(EC_DATA_PORT, (byte)((addr >> 8) & 0xFF));

                PawnIODriver.WriteIoPortByte(EC_ADDR_PORT, 0x2E);
                PawnIODriver.WriteIoPortByte(EC_DATA_PORT, 0x10);
                PawnIODriver.WriteIoPortByte(EC_ADDR_PORT, 0x2F);
                PawnIODriver.WriteIoPortByte(EC_DATA_PORT, (byte)(addr & 0xFF));

                PawnIODriver.WriteIoPortByte(EC_ADDR_PORT, 0x2E);
                PawnIODriver.WriteIoPortByte(EC_DATA_PORT, 0x12);
                PawnIODriver.WriteIoPortByte(EC_ADDR_PORT, 0x2F);
                PawnIODriver.WriteIoPortByte(EC_DATA_PORT, value);
            }
        }

        private static void WriteECByteArray(ushort startAddr, byte[] data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                WriteECByte((ushort)(startAddr + i), data[i]);
            }
        }

        public static void WriteFanRpmPoints(byte[] fan1RpmPoints, byte[] fan2RpmPoints)
        {
            WriteECByteArray((ushort)ECWriteRegisters.FAN1_RPM_ST_ADDR, fan1RpmPoints);
            WriteECByteArray((ushort)ECWriteRegisters.FAN2_RPM_ST_ADDR, fan2RpmPoints);
        }

        }
    internal enum ECWriteRegisters : ushort { FAN1_RPM_ST_ADDR = 0xC551, FAN2_RPM_ST_ADDR = 0xC541 }
}
