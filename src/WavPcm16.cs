using System;

namespace CupheadHallownest
{
    internal static class WavPcm16
    {
        internal static bool TryRead(byte[] data, out int channels, out int rate, out int offset, out int sampleCount)
        {
            channels = rate = offset = sampleCount = 0;
            if (data == null || data.Length < 12 || !IsId(data, 0, "RIFF") || !IsId(data, 8, "WAVE"))
                return false;

            int riffSize = BitConverter.ToInt32(data, 4);
            if (riffSize < 4 || riffSize > data.Length - 8) return false;
            int limit = riffSize + 8;
            int pcmBytes = 0;
            int blockAlign = 0;
            for (int pos = 12; pos <= limit - 8;)
            {
                int payload = pos + 8;
                int size = BitConverter.ToInt32(data, pos + 4);
                if (size < 0 || size > limit - payload || ((size & 1) != 0 && size == limit - payload))
                    return false;

                if (IsId(data, pos, "fmt "))
                {
                    if (size < 16 || BitConverter.ToUInt16(data, payload) != 1 ||
                        BitConverter.ToUInt16(data, payload + 14) != 16) return false;
                    channels = BitConverter.ToUInt16(data, payload + 2);
                    rate = BitConverter.ToInt32(data, payload + 4);
                    blockAlign = BitConverter.ToUInt16(data, payload + 12);
                }
                else if (IsId(data, pos, "data") && offset == 0)
                {
                    offset = payload;
                    pcmBytes = size;
                }
                pos = payload + size + (size & 1);
            }

            if (channels <= 0 || rate <= 0 || blockAlign != channels * 2 ||
                pcmBytes <= 0 || pcmBytes % blockAlign != 0) return false;
            sampleCount = pcmBytes / 2;
            return true;
        }

        private static bool IsId(byte[] data, int offset, string id) =>
            data[offset] == id[0] && data[offset + 1] == id[1] && data[offset + 2] == id[2] && data[offset + 3] == id[3];
    }
}
