using System;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// Original procedural synthesizer that produces every music loop and sound effect in the game.
    /// The editor build step renders these into .wav files (Assets/Game/Audio); at runtime the same code is the
    /// fallback if a clip is ever missing, so there can never be a broken audio reference.
    /// </summary>
    public static class ProceduralAudio
    {
        public const int MusicRate = 32000;
        public const int SfxRate = 44100;

        public static readonly string[] MusicIds = { "Menu", "Jungle", "Dungeon", "Puzzle", "Boss", "Final" };
        public static readonly string[] SfxIds =
        {
            "Footstep", "Jump", "Land", "KeyCollect", "DoorOpen", "GateSlam", "TrapActivate", "Spikes", "Swing",
            "PuzzleClick", "PuzzleSolved", "BossAttack", "BossProjectile", "BossCharge", "BossLaugh", "BossHit",
            "BossDefeat", "PlayerHurt", "PlayerAttack", "Impact", "ArtifactActivate", "Victory", "GameOver",
            "UIClick", "UIHover", "Notify", "Dodge", "EnemyDeath", "Crumble", "Heal", "Teleport"
        };

        public static bool IsMusic(string id) => Array.IndexOf(MusicIds, id) >= 0;

        public static float[] Render(string id, out int rate, out int channels)
        {
            channels = 1;
            if (IsMusic(id)) { rate = MusicRate; channels = 2; return RenderMusic(id); }
            rate = SfxRate;
            return RenderSfx(id);
        }

        public static AudioClip CreateClip(string id)
        {
            var data = Render(id, out int rate, out int ch);
            var clip = AudioClip.Create(id, data.Length / ch, ch, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------------ helpers
        const float TAU = Mathf.PI * 2f;
        static float Note(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);
        static float Sat(float x) => (float)Math.Tanh(x);

        struct Rng
        {
            uint s;
            public Rng(uint seed) { s = seed == 0 ? 1u : seed; }
            public float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / (float)0xFFFFFF; }
            public float Bi() => Next() * 2f - 1f;
        }

        /// <summary>Rounds a frequency so it completes a whole number of cycles in the loop -> seamless looping.</summary>
        static float LoopF(float f, float loopSeconds) => Mathf.Max(1, Mathf.Round(f * loopSeconds)) / loopSeconds;

        static float Env(float t, float a, float d) => t < 0 ? 0 : (t < a ? t / a : Mathf.Exp(-(t - a) / d));

        static void Normalize(float[] buf, float peak)
        {
            float m = 0.0001f;
            foreach (var v in buf) m = Mathf.Max(m, Mathf.Abs(v));
            float g = peak / m;
            for (int i = 0; i < buf.Length; i++) buf[i] *= g;
        }

        // ------------------------------------------------------------------ music
        static float[] RenderMusic(string id)
        {
            float len = id == "Boss" ? 19.2f : 24f;
            int n = Mathf.RoundToInt(len * MusicRate);
            var L = new float[n]; var R = new float[n];
            var rng = new Rng((uint)id.GetHashCode());
            switch (id)
            {
                case "Menu": Pads(L, R, len, new[] { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 48, 52, 55 }, new[] { 55, 59, 62 } }, 0.5f); Wind(L, R, len, 0.10f, ref rng); Bells(L, R, len, new[] { 69, 72, 76, 74, 72, 67 }, 4, ref rng, 0.20f); Drone(L, R, len, 45, 0.25f); break;
                case "Jungle": Pads(L, R, len, new[] { new[] { 50, 57, 62 }, new[] { 48, 55, 60 } }, 0.25f); Birds(L, R, len, ref rng); Insects(L, R, len, ref rng); Wind(L, R, len, 0.12f, ref rng); break;
                case "Dungeon": Drone(L, R, len, 38, 0.55f); Drone(L, R, len, 45, 0.25f); Wind(L, R, len, 0.16f, ref rng); Drips(L, R, len, ref rng); Pads(L, R, len, new[] { new[] { 50, 53, 57 }, new[] { 49, 53, 56 } }, 0.18f); break;
                case "Puzzle": Pads(L, R, len, new[] { new[] { 50, 57, 62, 65 }, new[] { 46, 53, 58, 62 }, new[] { 48, 55, 60, 64 }, new[] { 45, 52, 57, 61 } }, 0.35f); Arp(L, R, len, new[] { 62, 65, 69, 72, 74, 72, 69, 65 }, 0.375f, ref rng); Drone(L, R, len, 38, 0.25f); break;
                case "Boss": BossTrack(L, R, len, ref rng); break;
                case "Final": Pads(L, R, len, new[] { new[] { 60, 64, 67, 71 }, new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 64 }, new[] { 55, 59, 62, 67 } }, 0.55f); Choir(L, R, len); Bells(L, R, len, new[] { 79, 76, 72, 74, 76, 79, 81, 79 }, 3, ref rng, 0.25f); break;
            }
            // Gentle stereo reverb-ish smear (feedback delay) to add depth.
            Echo(L, MusicRate, 0.29f, 0.28f); Echo(R, MusicRate, 0.33f, 0.28f);
            var outBuf = new float[n * 2];
            for (int i = 0; i < n; i++) { outBuf[i * 2] = Sat(L[i]); outBuf[i * 2 + 1] = Sat(R[i]); }
            Normalize(outBuf, 0.8f);
            // Short crossfade of the loop seam.
            int fade = MusicRate / 20;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                for (int c = 0; c < 2; c++) outBuf[i * 2 + c] *= Mathf.Lerp(0.6f, 1f, k);
            }
            return outBuf;
        }

        static void Echo(float[] b, int rate, float delay, float fb)
        {
            int d = Mathf.RoundToInt(delay * rate);
            // wrap around so the echo tail also loops
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < b.Length; i++) b[i] += b[(i - d + b.Length) % b.Length] * fb * (pass == 0 ? 1f : 0.5f);
        }

        static void Pads(float[] L, float[] R, float len, int[][] chords, float gain)
        {
            int n = L.Length; float seg = len / chords.Length;
            for (int c = 0; c < chords.Length; c++)
            {
                foreach (int note in chords[c])
                {
                    for (int v = 0; v < 3; v++)
                    {
                        float f = Note(note) * (1f + (v - 1) * 0.004f);
                        float pan = 0.5f + (v - 1) * 0.35f;
                        for (int i = 0; i < n; i++)
                        {
                            float t = i / (float)MusicRate;
                            float local = t - c * seg; if (local < -0.01f) local += len; // wrap last chord's tail
                            if (local < 0 || local > seg + 1.5f) continue;
                            float env = Mathf.Clamp01(local / 1.6f) * Mathf.Clamp01((seg + 1.5f - local) / 2.2f);
                            float ph = TAU * f * t;
                            float s = (Mathf.Sin(ph) + 0.35f * Mathf.Sin(ph * 2f) + 0.12f * Mathf.Sin(ph * 3f)) * env * gain * 0.09f;
                            L[i] += s * (1 - pan); R[i] += s * pan;
                        }
                    }
                }
            }
        }

        static void Drone(float[] L, float[] R, float len, int midi, float gain)
        {
            float f = LoopF(Note(midi), len), lfo = LoopF(0.08f, len);
            for (int i = 0; i < L.Length; i++)
            {
                float t = i / (float)MusicRate;
                float m = 0.6f + 0.4f * Mathf.Sin(TAU * lfo * t);
                float s = (Mathf.Sin(TAU * f * t) + 0.5f * Mathf.Sin(TAU * f * 2.003f * t) * m + 0.25f * Mathf.Sin(TAU * f * 1.5f * t)) * gain * 0.25f * m;
                L[i] += s; R[i] += s;
            }
        }

        static void Wind(float[] L, float[] R, float len, float gain, ref Rng rng)
        {
            float lpL = 0, lpR = 0, lfo = LoopF(0.11f, len);
            for (int i = 0; i < L.Length; i++)
            {
                float t = i / (float)MusicRate;
                float cut = 0.012f + 0.01f * (0.5f + 0.5f * Mathf.Sin(TAU * lfo * t));
                lpL += (rng.Bi() - lpL) * cut; lpR += (rng.Bi() - lpR) * cut;
                L[i] += lpL * gain * 3f; R[i] += lpR * gain * 3f;
            }
        }

        static void Bells(float[] L, float[] R, float len, int[] notes, int perBar, ref Rng rng, float gain)
        {
            float step = len / (notes.Length * perBar / 2f);
            int k = 0;
            for (float t0 = 0.5f; t0 < len - 0.2f; t0 += step, k++)
            {
                if (rng.Next() < 0.25f) continue;
                float f = Note(notes[k % notes.Length]); float pan = rng.Next();
                AddTone(L, R, MusicRate, t0, 3.5f, f, gain * 0.5f, pan, true);
            }
        }

        static void AddTone(float[] L, float[] R, int rate, float start, float dur, float f, float gain, float pan, bool bell)
        {
            int s0 = Mathf.RoundToInt(start * rate), cnt = Mathf.RoundToInt(dur * rate);
            for (int j = 0; j < cnt; j++)
            {
                int i = (s0 + j) % L.Length; float t = j / (float)rate;
                float e = Env(t, 0.005f, bell ? dur * 0.3f : dur * 0.15f);
                float s = bell ? Mathf.Sin(TAU * f * t) + 0.4f * Mathf.Sin(TAU * f * 2.76f * t) * Mathf.Exp(-t * 3) + 0.2f * Mathf.Sin(TAU * f * 5.4f * t) * Mathf.Exp(-t * 6)
                               : Mathf.Sin(TAU * f * t + 1.5f * Mathf.Sin(TAU * f * 2f * t) * Mathf.Exp(-t * 8));
                s *= e * gain;
                L[i] += s * (1 - pan); R[i] += s * pan;
            }
        }

        static void Arp(float[] L, float[] R, float len, int[] notes, float step, ref Rng rng)
        {
            int k = 0;
            for (float t = 0; t < len - 0.1f; t += step, k++)
                AddTone(L, R, MusicRate, t, 1.6f, Note(notes[k % notes.Length]), 0.22f, 0.3f + 0.4f * rng.Next(), false);
        }

        static void Birds(float[] L, float[] R, float len, ref Rng rng)
        {
            for (int b = 0; b < 22; b++)
            {
                float t0 = rng.Next() * (len - 1); float f0 = 2200 + rng.Next() * 2200; float pan = rng.Next();
                int chirps = 2 + (int)(rng.Next() * 4);
                for (int c = 0; c < chirps; c++)
                {
                    int s0 = Mathf.RoundToInt((t0 + c * 0.13f) * MusicRate), cnt = MusicRate / 11;
                    for (int j = 0; j < cnt; j++)
                    {
                        int i = (s0 + j) % L.Length; float t = j / (float)MusicRate;
                        float f = f0 * (1f + 0.35f * Mathf.Sin(t * 40f));
                        float s = Mathf.Sin(TAU * f * t) * Mathf.Sin(Mathf.PI * j / cnt) * 0.07f;
                        L[i] += s * (1 - pan); R[i] += s * pan;
                    }
                }
            }
        }

        static void Insects(float[] L, float[] R, float len, ref Rng rng)
        {
            float am = LoopF(28f, len), slow = LoopF(0.25f, len), hp = 0, prev = 0;
            for (int i = 0; i < L.Length; i++)
            {
                float t = i / (float)MusicRate; float x = rng.Bi();
                hp = 0.9f * (hp + x - prev); prev = x;
                float s = hp * (0.5f + 0.5f * Mathf.Sin(TAU * am * t)) * (0.5f + 0.5f * Mathf.Sin(TAU * slow * t)) * 0.035f;
                L[i] += s; R[i] += s * 0.7f;
            }
        }

        static void Drips(float[] L, float[] R, float len, ref Rng rng)
        {
            for (int d = 0; d < 14; d++)
                AddTone(L, R, MusicRate, rng.Next() * len, 0.5f, 900 + rng.Next() * 900, 0.18f, rng.Next(), true);
        }

        static void Choir(float[] L, float[] R, float len)
        {
            int[] notes = { 72, 76, 79 };
            float vib = LoopF(5f, len);
            for (int i = 0; i < L.Length; i++)
            {
                float t = i / (float)MusicRate; float s = 0;
                foreach (var nt in notes)
                {
                    float f = LoopF(Note(nt), len);
                    float ph = TAU * f * t + 0.02f * Mathf.Sin(TAU * vib * t);
                    s += Mathf.Sin(ph) * 0.5f + Mathf.Sin(ph * 2) * 0.25f + Mathf.Sin(ph * 3) * 0.12f + Mathf.Sin(ph * 5) * 0.05f;
                }
                float sw = 0.5f + 0.5f * Mathf.Sin(TAU * LoopF(0.0833f, len) * t);
                s *= 0.03f * (0.4f + 0.6f * sw);
                L[i] += s; R[i] += s;
            }
        }

        static void BossTrack(float[] L, float[] R, float len, ref Rng rng)
        {
            float beat = 60f / 125f; // 125 bpm, 40 beats = 19.2s
            int[] bass = { 38, 38, 41, 38, 43, 41, 38, 36 };
            int b = 0;
            for (float t = 0; t < len - 0.01f; t += beat, b++)
            {
                // taiko-like drum
                Drum(L, R, t, 1f);
                if (b % 2 == 1) Drum(L, R, t + beat * 0.5f, 0.55f);
                if (b % 4 == 3) Drum(L, R, t + beat * 0.75f, 0.45f);
                // driving bass
                float f = Note(bass[(b / 2) % bass.Length]);
                for (int h = 0; h < 2; h++) Saw(L, R, t + h * beat * 0.5f, beat * 0.45f, f, 0.22f);
                // stabs
                if (b % 8 == 0) foreach (int nt in new[] { 62, 65, 69 }) Saw(L, R, t, beat * 1.6f, Note(nt), 0.08f);
                // hi-hat
                Hat(L, R, t + beat * 0.5f, ref rng);
            }
            Drone(L, R, len, 26, 0.6f);
        }

        static void Drum(float[] L, float[] R, float start, float gain)
        {
            int s0 = Mathf.RoundToInt(start * MusicRate), cnt = MusicRate / 3;
            var rng = new Rng((uint)(s0 + 7));
            for (int j = 0; j < cnt; j++)
            {
                int i = (s0 + j) % L.Length; float t = j / (float)MusicRate;
                float f = 55f + 90f * Mathf.Exp(-t * 30);
                float s = (Mathf.Sin(TAU * f * t) * Mathf.Exp(-t * 9) + rng.Bi() * Mathf.Exp(-t * 60) * 0.3f) * gain * 0.9f;
                L[i] += s; R[i] += s;
            }
        }

        static void Saw(float[] L, float[] R, float start, float dur, float f, float gain)
        {
            int s0 = Mathf.RoundToInt(start * MusicRate), cnt = Mathf.RoundToInt(dur * MusicRate); float lp = 0;
            for (int j = 0; j < cnt; j++)
            {
                int i = (s0 + j) % L.Length; float t = j / (float)MusicRate;
                float saw = 2f * (t * f - Mathf.Floor(t * f + 0.5f));
                lp += (saw - lp) * 0.12f;
                float e = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((dur - t) / 0.05f);
                float s = lp * e * gain;
                L[i] += s; R[i] += s;
            }
        }

        static void Hat(float[] L, float[] R, float start, ref Rng rng)
        {
            int s0 = Mathf.RoundToInt(start * MusicRate), cnt = MusicRate / 25; float prev = 0;
            for (int j = 0; j < cnt; j++)
            {
                int i = (s0 + j) % L.Length; float x = rng.Bi(); float hp = x - prev; prev = x;
                float s = hp * Mathf.Exp(-j / (float)cnt * 5) * 0.06f;
                L[i] += s * 0.6f; R[i] += s;
            }
        }

        // ------------------------------------------------------------------ sfx
        static float[] RenderSfx(string id)
        {
            var rng = new Rng((uint)id.GetHashCode());
            float dur = SfxDuration(id);
            int n = Mathf.RoundToInt(dur * SfxRate);
            var b = new float[n];
            float lp = 0, lp2 = 0, prev = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SfxRate, u = t / dur, x = rng.Bi(), s = 0;
                switch (id)
                {
                    case "Footstep": lp += (x - lp) * 0.08f; s = lp * Env(t, 0.003f, 0.03f) * 2.5f + Mathf.Sin(TAU * 90 * t) * Env(t, 0.002f, 0.02f) * 0.5f; break;
                    case "Jump": lp += (x - lp) * 0.2f; s = lp * Env(t, 0.01f, 0.06f) + Mathf.Sin(TAU * (200 + 300 * u) * t) * Env(t, 0.01f, 0.05f) * 0.3f; break;
                    case "Land": lp += (x - lp) * 0.05f; s = lp * Env(t, 0.002f, 0.06f) * 3f + Mathf.Sin(TAU * 70 * t) * Env(t, 0.002f, 0.05f); break;
                    case "KeyCollect": s = Chime(t, new[] { 76, 79, 83, 88 }, 0.07f); break;
                    case "DoorOpen": lp += (x - lp) * 0.03f; s = lp * 3f * Mathf.Sin(Mathf.PI * u) * (0.7f + 0.3f * Mathf.Sin(TAU * 13 * t)) + Mathf.Sin(TAU * 45 * t) * 0.3f * Mathf.Sin(Mathf.PI * u); break;
                    case "GateSlam": lp += (x - lp) * 0.04f; s = (lp * 4f + Mathf.Sin(TAU * (50 - 20 * u) * t) * 1.2f) * Env(t, 0.003f, 0.35f); break;
                    case "TrapActivate": s = (Mathf.Sin(TAU * 1200 * t) * 0.4f + x * 0.6f) * Env(t, 0.001f, 0.04f) + Mathf.Sin(TAU * 300 * t) * Env(t - 0.06f, 0.001f, 0.05f) * 0.5f; break;
                    case "Spikes": lp += (x - lp) * 0.4f; s = lp * Env(t, 0.002f, 0.08f) + Mathf.Sin(TAU * 2400 * t) * Env(t, 0.001f, 0.05f) * 0.3f; break;
                    case "Swing": lp += (x - lp) * (0.02f + 0.15f * Mathf.Sin(Mathf.PI * u)); s = lp * Mathf.Sin(Mathf.PI * u) * 2.5f; break;
                    case "PuzzleClick": lp += (x - lp) * 0.1f; s = lp * Env(t, 0.002f, 0.05f) * 2 + Mathf.Sin(TAU * 140 * t) * Env(t, 0.002f, 0.12f) * 0.6f; break;
                    case "PuzzleSolved": s = Chime(t, new[] { 62, 66, 69, 74, 78 }, 0.12f) + Mathf.Sin(TAU * 73 * t) * Mathf.Sin(Mathf.PI * u) * 0.3f; break;
                    case "BossAttack": lp += (x - lp) * (0.05f + 0.3f * Mathf.Sin(Mathf.PI * u)); s = lp * Mathf.Sin(Mathf.PI * u) * 2.5f + Mathf.Sin(TAU * (90 + 60 * u) * t) * Mathf.Sin(Mathf.PI * u) * 0.3f; break;
                    case "BossProjectile": s = Mathf.Sin(TAU * (900 - 600 * u) * t + 3 * Mathf.Sin(TAU * 30 * t)) * Env(t, 0.01f, 0.2f) * 0.6f; break;
                    case "BossCharge": lp += (x - lp) * 0.06f; s = (lp * 2 + Mathf.Sin(TAU * (60 + 140 * u) * t) * 0.6f) * Mathf.Clamp01(u * 3) * Mathf.Clamp01((1 - u) * 6); break;
                    case "BossLaugh":
                        {
                            float syl = (t * 6.5f) % 1f; float fq = 170 - 40 * u + 25 * Mathf.Sin(TAU * 6.5f * t);
                            float ph = TAU * fq * t;
                            float voice = Mathf.Sin(ph) + 0.6f * Mathf.Sin(ph * 2) + 0.4f * Mathf.Sin(ph * 3) + 0.3f * Mathf.Sin(ph * 4.5f);
                            s = voice * Mathf.Sin(Mathf.PI * Mathf.Clamp01(syl * 1.4f)) * Mathf.Sin(Mathf.PI * u) * 0.35f + x * 0.05f * Mathf.Sin(Mathf.PI * u);
                            break;
                        }
                    case "BossHit": lp += (x - lp) * 0.2f; s = (lp + Mathf.Sin(TAU * 220 * t) * 0.6f) * Env(t, 0.002f, 0.07f); break;
                    case "BossDefeat": lp += (x - lp) * 0.03f; s = (Mathf.Sin(TAU * (220 * (1 - 0.7f * u)) * t) * 0.5f + lp * 2.5f) * Mathf.Sin(Mathf.PI * Mathf.Min(1, u * 1.2f)) + Chime(Mathf.Max(0, t - 1.4f), new[] { 69, 72, 76 }, 0.15f) * (t > 1.4f ? 1 : 0); break;
                    case "PlayerHurt": s = Mathf.Sin(TAU * (180 - 80 * u) * t) * Env(t, 0.01f, 0.08f) * 0.7f + x * Env(t, 0.001f, 0.03f) * 0.4f; break;
                    case "PlayerAttack": lp += (x - lp) * (0.05f + 0.4f * u); s = lp * Mathf.Sin(Mathf.PI * u) * 2.2f; break;
                    case "Impact": lp += (x - lp) * 0.15f; s = (lp * 1.5f + Mathf.Sin(TAU * 160 * t)) * Env(t, 0.001f, 0.05f); break;
                    case "ArtifactActivate": s = Chime(t, new[] { 60, 64, 67, 72, 76, 79, 84 }, 0.22f) * 0.8f + Mathf.Sin(TAU * (110 + 220 * u) * t) * Mathf.Sin(Mathf.PI * u) * 0.25f; break;
                    case "Victory": s = Fanfare(t); break;
                    case "GameOver": s = Chime(t, new[] { 57, 53, 50, 45 }, 0.45f) * 0.9f; break;
                    case "UIClick": s = Mathf.Sin(TAU * 900 * t) * Env(t, 0.001f, 0.02f) * 0.6f + x * Env(t, 0.001f, 0.005f) * 0.3f; break;
                    case "UIHover": s = Mathf.Sin(TAU * 1400 * t) * Env(t, 0.001f, 0.015f) * 0.25f; break;
                    case "Notify": s = Chime(t, new[] { 72, 79 }, 0.09f) * 0.7f; break;
                    case "Dodge": lp += (x - lp) * 0.08f; s = lp * Mathf.Sin(Mathf.PI * u) * 2f; break;
                    case "EnemyDeath": lp += (x - lp) * 0.04f; s = (lp * 3 + Mathf.Sin(TAU * (120 - 80 * u) * t) * 0.6f) * Env(t, 0.01f, 0.25f); break;
                    case "Crumble": lp += (x - lp) * 0.06f; lp2 += (lp - lp2) * 0.3f; s = lp2 * 4f * Env(t, 0.01f, 0.4f) * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(TAU * 9 * t))); break;
                    case "Heal": s = Chime(t, new[] { 67, 71, 74, 79 }, 0.06f) * 0.6f; break;
                    case "Teleport": s = Mathf.Sin(TAU * (300 + 1500 * u * u) * t) * Mathf.Sin(Mathf.PI * u) * 0.4f + x * 0.1f * Mathf.Sin(Mathf.PI * u); break;
                }
                prev = x;
                b[i] = s;
            }
            // tiny fade in/out to avoid clicks
            int f = Mathf.Min(64, n / 4);
            for (int i = 0; i < f; i++) { float k = i / (float)f; b[i] *= k; b[n - 1 - i] *= k; }
            Normalize(b, id == "Footstep" || id == "UIHover" ? 0.5f : 0.9f);
            return b;
        }

        static float SfxDuration(string id)
        {
            switch (id)
            {
                case "Footstep": return 0.12f;
                case "UIClick": case "UIHover": return 0.08f;
                case "Jump": case "Land": case "Impact": case "BossHit": case "Spikes": case "TrapActivate": case "PuzzleClick": return 0.3f;
                case "PlayerAttack": case "Swing": case "Dodge": return 0.35f;
                case "PlayerHurt": case "BossAttack": return 0.45f;
                case "BossProjectile": return 0.6f;
                case "KeyCollect": case "Notify": case "Heal": return 1.4f;
                case "DoorOpen": return 2.2f;
                case "GateSlam": case "Crumble": case "EnemyDeath": case "Teleport": return 1.2f;
                case "BossCharge": return 0.9f;
                case "BossLaugh": return 1.8f;
                case "PuzzleSolved": return 2.2f;
                case "BossDefeat": return 3.2f;
                case "ArtifactActivate": return 4.5f;
                case "Victory": return 4f;
                case "GameOver": return 3.5f;
            }
            return 0.5f;
        }

        static float Chime(float t, int[] notes, float spacing)
        {
            float s = 0;
            for (int k = 0; k < notes.Length; k++)
            {
                float lt = t - k * spacing; if (lt < 0) continue;
                float f = Note(notes[k]);
                s += (Mathf.Sin(TAU * f * lt) + 0.3f * Mathf.Sin(TAU * f * 2.01f * lt) * Mathf.Exp(-lt * 4)) * Env(lt, 0.004f, 0.5f);
            }
            return s * 0.4f;
        }

        static float Fanfare(float t)
        {
            // Brassy ascending motif ending in a held major chord.
            (float st, float d, int n)[] seq = { (0f, 0.22f, 60), (0.25f, 0.22f, 64), (0.5f, 0.22f, 67), (0.75f, 0.5f, 72), (1.3f, 0.2f, 67), (1.55f, 2.4f, 72) };
            float s = 0;
            foreach (var (st, d, nt) in seq)
            {
                float lt = t - st; if (lt < 0 || lt > d + 0.4f) continue;
                float e = Mathf.Clamp01(lt / 0.03f) * Mathf.Clamp01((d + 0.4f - lt) / 0.4f);
                float f = Note(nt);
                for (int h = 1; h <= 6; h++) s += Mathf.Sin(TAU * f * h * lt) / h * e * 0.25f;
                if (st > 1.5f) { s += Mathf.Sin(TAU * Note(nt - 5) * lt) * e * 0.2f; s += Mathf.Sin(TAU * Note(nt - 8) * lt) * e * 0.2f; }
            }
            return s;
        }
    }
}
