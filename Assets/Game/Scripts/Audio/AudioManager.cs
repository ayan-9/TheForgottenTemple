using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// Central, persistent audio manager: crossfading music, pooled 2D sound effects, 3D one-shots and volume control.
    /// Master volume drives AudioListener.volume; music and sfx volumes scale their own sources.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        static AudioManager instance;
        public static AudioManager Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("[AudioManager]");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<AudioManager>();
                    instance.Init();
                }
                return instance;
            }
        }

        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource musicA, musicB;
        readonly List<AudioSource> sfxPool = new List<AudioSource>();
        string currentMusic;
        Coroutine musicFade;
        float musicVol = 0.6f, sfxVol = 0.85f;

        void Init()
        {
            var lib = Resources.Load<AudioLibrary>("AudioLibrary");
            if (lib != null) foreach (var e in lib.clips) if (e.clip != null) clips[e.id] = e.clip;
            musicA = NewSource(true); musicB = NewSource(true);
            for (int i = 0; i < 12; i++) sfxPool.Add(NewSource(false));
            ApplyVolumes(SaveManager.MasterVolume, SaveManager.MusicVolume, SaveManager.SfxVolume);
        }

        AudioSource NewSource(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0;
            return s;
        }

        AudioClip Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!clips.TryGetValue(id, out var c) || c == null)
            {
                c = ProceduralAudio.CreateClip(id); // fallback: synthesize on demand
                clips[id] = c;
            }
            return c;
        }

        public void ApplyVolumes(float master, float music, float sfx)
        {
            AudioListener.volume = master;
            musicVol = music; sfxVol = sfx;
            if (musicFade == null)
            {
                if (musicA.isPlaying) musicA.volume = musicVol;
                if (musicB.isPlaying) musicB.volume = musicVol;
            }
        }

        public float SfxVolume => sfxVol;

        public void PlayMusic(string id, float fade = 1.5f)
        {
            if (id == currentMusic && (musicA.isPlaying || musicB.isPlaying)) return;
            currentMusic = id;
            if (musicFade != null) StopCoroutine(musicFade);
            musicFade = StartCoroutine(CrossFade(Get(id), fade));
        }

        public void FadeOutMusic(float time)
        {
            currentMusic = null;
            if (musicFade != null) StopCoroutine(musicFade);
            musicFade = StartCoroutine(CrossFade(null, time));
        }

        IEnumerator CrossFade(AudioClip next, float time)
        {
            var from = musicA.isPlaying ? musicA : musicB;
            var to = from == musicA ? musicB : musicA;
            float fromStart = from.volume;
            if (next != null) { to.clip = next; to.volume = 0; to.Play(); }
            for (float t = 0; t < time; t += Time.unscaledDeltaTime)
            {
                float k = t / time;
                from.volume = fromStart * (1 - k);
                if (next != null) to.volume = musicVol * k;
                yield return null;
            }
            from.Stop();
            if (next != null) to.volume = musicVol;
            musicFade = null;
        }

        /// <summary>Plays a 2D sound effect.</summary>
        public void Play(string id, float volume = 1f, float pitch = 1f)
        {
            var clip = Get(id);
            if (clip == null) return;
            AudioSource src = null;
            foreach (var s in sfxPool) if (!s.isPlaying) { src = s; break; }
            if (src == null) src = sfxPool[0];
            src.pitch = pitch;
            src.PlayOneShot(clip, volume * sfxVol);
        }

        /// <summary>Plays a 3D positional sound effect.</summary>
        public void PlayAt(string id, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            var clip = Get(id);
            if (clip == null) return;
            var go = new GameObject("SFX_" + id);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.volume = volume * sfxVol; s.pitch = pitch;
            s.spatialBlend = 0.85f; s.minDistance = 4f; s.maxDistance = 40f; s.rolloffMode = AudioRolloffMode.Linear;
            s.Play();
            Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }
    }
}
