using System;
using System.IO;

namespace HOI
{
    /// <summary>
    /// 把 ModuleSounds\declare_war_source.wav 按百分比缩放成 declare_war.wav。
    ///
    /// 为什么不用 SoundEvent 的音量接口：Bannerlord 没有暴露 per-event 音量，
    /// module_sound 的 volume multiplier 又只存在于静态 XML 里。这里直接在 PCM
    /// 样本上乘系数，最确定：音量改成多少，实际播放的就是多少。
    ///
    /// 源文件只在 OnSubModuleLoad 读一次、目标文件只在启动时写一次；
    /// 管理器改完音量要重启游戏/服务器才生效。
    /// </summary>
    internal static class WavVolume
    {
        public static bool Apply(string sourcePath, string targetPath, float volume, out string error)
        {
            error = null;

            try
            {
                if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
                {
                    error = "源文件不存在: " + sourcePath;
                    return false;
                }

                byte[] src = File.ReadAllBytes(sourcePath);
                int channels;
                int rate;
                int dataOffset;
                int dataLength;
                if (!TryReadPcm16(src, out channels, out rate, out dataOffset, out dataLength, out error))
                {
                    return false;
                }

                if (volume < 0f) volume = 0f;
                if (volume > 1f) volume = 1f;

                byte[] dst = new byte[44 + dataLength];
                WriteAscii(dst, 0, "RIFF");
                WriteInt32(dst, 4, 36 + dataLength);
                WriteAscii(dst, 8, "WAVE");
                WriteAscii(dst, 12, "fmt ");
                WriteInt32(dst, 16, 16);
                WriteInt16(dst, 20, 1); // PCM
                WriteInt16(dst, 22, (short)channels);
                WriteInt32(dst, 24, rate);
                WriteInt32(dst, 28, rate * channels * 2);
                WriteInt16(dst, 32, (short)(channels * 2));
                WriteInt16(dst, 34, 16);
                WriteAscii(dst, 36, "data");
                WriteInt32(dst, 40, dataLength);

                int outIndex = 44;
                for (int i = 0; i < dataLength; i += 2)
                {
                    short sample = BitConverter.ToInt16(src, dataOffset + i);
                    int scaled = (int)(sample * volume);
                    if (scaled > 32767) scaled = 32767;
                    if (scaled < -32768) scaled = -32768;
                    dst[outIndex] = (byte)(scaled & 0xFF);
                    dst[outIndex + 1] = (byte)((scaled >> 8) & 0xFF);
                    outIndex += 2;
                }

                File.WriteAllBytes(targetPath, dst);
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        private static bool TryReadPcm16(byte[] bytes, out int channels, out int rate,
            out int dataOffset, out int dataLength, out string error)
        {
            channels = 0;
            rate = 0;
            dataOffset = 0;
            dataLength = 0;
            error = null;

            if (bytes == null || bytes.Length < 44
                || Ascii(bytes, 0, 4) != "RIFF" || Ascii(bytes, 8, 4) != "WAVE")
            {
                error = "不是 RIFF/WAVE 文件";
                return false;
            }

            int fmtOffset = -1;
            int idx = 12;
            while (idx + 8 <= bytes.Length)
            {
                string chunk = Ascii(bytes, idx, 4);
                int size = BitConverter.ToInt32(bytes, idx + 4);
                if (size < 0 || idx + 8 + size > bytes.Length)
                {
                    error = "WAV chunk 越界: " + chunk;
                    return false;
                }

                if (chunk == "fmt ")
                {
                    fmtOffset = idx;
                }
                else if (chunk == "data")
                {
                    dataOffset = idx + 8;
                    dataLength = size;
                    break;
                }

                idx += 8 + size;
            }

            if (fmtOffset < 0 || dataOffset <= 0)
            {
                error = "缺少 fmt/data chunk";
                return false;
            }

            if (fmtOffset + 24 > bytes.Length)
            {
                error = "fmt chunk 太短";
                return false;
            }

            int audioFormat = BitConverter.ToInt16(bytes, fmtOffset + 8);
            channels = BitConverter.ToInt16(bytes, fmtOffset + 10);
            rate = BitConverter.ToInt32(bytes, fmtOffset + 12);
            int bits = BitConverter.ToInt16(bytes, fmtOffset + 22);

            if (audioFormat != 1 || bits != 16 || channels <= 0 || rate <= 0)
            {
                error = "只支持 16-bit PCM（format=" + audioFormat + ", bits=" + bits + "）";
                return false;
            }

            if (dataLength % 2 != 0)
            {
                dataLength--;
            }

            return true;
        }

        private static string Ascii(byte[] bytes, int offset, int count)
        {
            return System.Text.Encoding.ASCII.GetString(bytes, offset, count);
        }

        private static void WriteAscii(byte[] bytes, int offset, string text)
        {
            byte[] data = System.Text.Encoding.ASCII.GetBytes(text);
            Array.Copy(data, 0, bytes, offset, data.Length);
        }

        private static void WriteInt32(byte[] bytes, int offset, int value)
        {
            byte[] data = BitConverter.GetBytes(value);
            Array.Copy(data, 0, bytes, offset, 4);
        }

        private static void WriteInt16(byte[] bytes, int offset, short value)
        {
            byte[] data = BitConverter.GetBytes(value);
            Array.Copy(data, 0, bytes, offset, 2);
        }
    }
}
