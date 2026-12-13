using System;
using System.Collections.Generic;
using System.IO;
using System.Media;

namespace HakimiPet
{
    public enum PetSoundKind
    {
        Pat,
        Eat,
        Hiss,
        Done,
        LevelUp,
        Peek,
        Reminder,
        Jump
    }

    /// <summary>
    /// 轻量级内存合成音效（零外部音频文件，纯 16-bit PCM WAV 缓存，异步低音量播放）。
    /// </summary>
    public static class SoundFx
    {
        private const int SampleRate = 22050;
        private static readonly Dictionary<PetSoundKind, byte[]> Cache = new Dictionary<PetSoundKind, byte[]>();
        private static readonly object SyncLock = new object();
        private static DateTime _lastPlayUtc = DateTime.MinValue;

        public static bool Enabled = true;

        public static void Play(PetSoundKind kind)
        {
            if (!Enabled) return;
            DateTime now = DateTime.UtcNow;
            if ((now - _lastPlayUtc).TotalMilliseconds < 90) return;
            _lastPlayUtc = now;

            try
            {
                byte[] wav;
                lock (SyncLock)
                {
                    if (!Cache.TryGetValue(kind, out wav))
                    {
                        wav = Synthesize(kind);
                        Cache[kind] = wav;
                    }
                }
                if (wav == null || wav.Length == 0) return;
                MemoryStream ms = new MemoryStream(wav);
                SoundPlayer player = new SoundPlayer(ms);
                player.Play();
            }
            catch
            {
            }
        }

        private static byte[] Synthesize(PetSoundKind kind)
        {
            switch (kind)
            {
                case PetSoundKind.Pat:
                    return BuildChime(new double[] { 523.25, 659.25 }, new double[] { 0.09, 0.14 }, 0.11);
                case PetSoundKind.Eat:
                    return BuildCrunchAndPing();
                case PetSoundKind.Hiss:
                    return BuildSoftHiss();
                case PetSoundKind.Done:
                    return BuildChime(new double[] { 523.25, 659.25, 783.99, 1046.50 }, new double[] { 0.08, 0.08, 0.09, 0.20 }, 0.13);
                case PetSoundKind.LevelUp:
                    return BuildChime(new double[] { 587.33, 739.99, 880.00, 1174.66 }, new double[] { 0.09, 0.09, 0.10, 0.26 }, 0.14);
                case PetSoundKind.Peek:
                    return BuildSweep(420.0, 680.0, 0.11, 0.09);
                case PetSoundKind.Jump:
                    return BuildSweep(360.0, 760.0, 0.14, 0.10);
                case PetSoundKind.Reminder:
                    return BuildChime(new double[] { 659.25, 880.00, 659.25 }, new double[] { 0.14, 0.14, 0.24 }, 0.12);
                default:
                    return BuildSweep(440.0, 520.0, 0.08, 0.08);
            }
        }

        private static byte[] BuildChime(double[] freqs, double[] durations, double amp)
        {
            int totalSamples = 0;
            for (int i = 0; i < durations.Length; i++)
            {
                totalSamples += (int)(durations[i] * SampleRate);
            }
            short[] pcm = new short[totalSamples];
            int cursor = 0;
            for (int n = 0; n < freqs.Length; n++)
            {
                int len = (int)(durations[n] * SampleRate);
                double f = freqs[n];
                for (int i = 0; i < len && cursor < totalSamples; i++, cursor++)
                {
                    double t = (double)i / SampleRate;
                    double env = Math.Min(1.0, i / (SampleRate * 0.008)) * Math.Exp(-t * 10.5);
                    double s = Math.Sin(2.0 * Math.PI * f * t) * 0.78 + Math.Sin(2.0 * Math.PI * f * 2.0 * t) * 0.22;
                    pcm[cursor] = ClampSample(s * env * amp);
                }
            }
            return EncodeWav(pcm);
        }

        private static byte[] BuildSweep(double fStart, double fEnd, double duration, double amp)
        {
            int len = (int)(duration * SampleRate);
            short[] pcm = new short[len];
            double phase = 0.0;
            for (int i = 0; i < len; i++)
            {
                double u = (double)i / Math.Max(1, len - 1);
                double f = fStart + (fEnd - fStart) * u;
                phase += 2.0 * Math.PI * f / SampleRate;
                double env = Math.Sin(u * Math.PI);
                pcm[i] = ClampSample(Math.Sin(phase) * env * amp);
            }
            return EncodeWav(pcm);
        }

        private static byte[] BuildCrunchAndPing()
        {
            int len = (int)(0.28 * SampleRate);
            short[] pcm = new short[len];
            Random rng = new Random(42);
            for (int i = 0; i < len; i++)
            {
                double t = (double)i / SampleRate;
                double v = 0.0;
                // Two tiny soft nibbles at 0.00..0.06s and 0.09..0.15s
                if ((t >= 0.0 && t < 0.055) || (t >= 0.09 && t < 0.145))
                {
                    double local = (t < 0.07) ? (t / 0.055) : ((t - 0.09) / 0.055);
                    double env = Math.Sin(local * Math.PI);
                    double noise = (rng.NextDouble() * 2.0 - 1.0);
                    v += noise * env * 0.085;
                }
                // Happy chime tail at 0.16..0.28s
                if (t >= 0.16)
                {
                    double lt = t - 0.16;
                    double env = Math.Min(1.0, lt / 0.01) * Math.Exp(-lt * 14.0);
                    v += Math.Sin(2.0 * Math.PI * 880.0 * lt) * env * 0.10;
                }
                pcm[i] = ClampSample(v);
            }
            return EncodeWav(pcm);
        }

        private static byte[] BuildSoftHiss()
        {
            int len = (int)(0.24 * SampleRate);
            short[] pcm = new short[len];
            Random rng = new Random(99);
            double prev = 0.0;
            for (int i = 0; i < len; i++)
            {
                double u = (double)i / Math.Max(1, len - 1);
                double env = Math.Sin(u * Math.PI) * (1.0 - 0.35 * u);
                double raw = rng.NextDouble() * 2.0 - 1.0;
                // Simple high-pass feel for cat hiss
                double hp = raw - prev * 0.65;
                prev = raw;
                double squeak = Math.Sin(2.0 * Math.PI * (760.0 - 280.0 * u) * ((double)i / SampleRate)) * 0.25;
                pcm[i] = ClampSample((hp * 0.65 + squeak) * env * 0.10);
            }
            return EncodeWav(pcm);
        }

        private static short ClampSample(double v)
        {
            if (v > 1.0) v = 1.0;
            else if (v < -1.0) v = -1.0;
            return (short)(v * 32767.0);
        }

        private static byte[] EncodeWav(short[] pcm)
        {
            int dataBytes = pcm.Length * 2;
            using (MemoryStream ms = new MemoryStream(44 + dataBytes))
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                bw.Write(new char[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new char[] { 'W', 'A', 'V', 'E' });
                bw.Write(new char[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)1); // Mono
                bw.Write(SampleRate);
                bw.Write(SampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new char[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < pcm.Length; i++)
                {
                    bw.Write(pcm[i]);
                }
                return ms.ToArray();
            }
        }
    }
}
