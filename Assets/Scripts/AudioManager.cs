using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Serializable]
    public struct SceneMusicEntry
    {
        public string sceneName;
        public AudioClip musicClip;
        [Range(0f, 1f)] public float volume;
    }

    [Header("Audio Sources")]
    public AudioSource musicSource;
    public AudioSource sfxSource;

    [Header("Sound Effects")]
    public AudioClip selectClip;
    public AudioClip deselectClip;
    public AudioClip ghostSpawnClip;
    public AudioClip miningClip;
    public AudioClip feedOreClip;
    public AudioClip upgradeClip;
    public AudioClip fairyBoostClip;

    [Header("Scene Background Music")]
    public List<SceneMusicEntry> sceneMusicList = new List<SceneMusicEntry>();
    public AudioClip defaultMusicClip;
    [Range(0f, 1f)] public float defaultMusicVolume = 0.5f;

    [Header("Pitch Variation")]
    [Range(0f, 0.3f)] public float sfxPitchJitter = 0.06f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (musicSource == null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.playOnAwake = false;
        }

        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
        }
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        PlayMusicForScene(SceneManager.GetActiveScene().name);
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlayMusicForScene(scene.name);
    }

    public void PlayMusicForScene(string sceneName)
    {
        if (musicSource == null) return;

        foreach (SceneMusicEntry entry in sceneMusicList)
        {
            if (entry.sceneName == sceneName)
            {
                if (entry.musicClip == null)
                {
                    musicSource.Stop();
                    musicSource.clip = null;
                    return;
                }

                if (musicSource.clip != entry.musicClip || !musicSource.isPlaying)
                {
                    musicSource.clip = entry.musicClip;
                    musicSource.volume = entry.volume;
                    musicSource.loop = true;
                    musicSource.Play();
                }
                else
                {
                    musicSource.volume = entry.volume;
                }
                return;
            }
        }

        if (defaultMusicClip != null && (musicSource.clip != defaultMusicClip || !musicSource.isPlaying))
        {
            musicSource.clip = defaultMusicClip;
            musicSource.volume = defaultMusicVolume;
            musicSource.loop = true;
            musicSource.Play();
        }
    }

    public void PlaySelect() => PlaySfx(selectClip);
    public void PlayDeselect() => PlaySfx(deselectClip);
    public void PlayGhostSpawn() => PlaySfx(ghostSpawnClip);
    public void PlayMining() => PlaySfx(miningClip);
    public void PlayFeedOre() => PlaySfx(feedOreClip);
    public void PlayUpgrade() => PlaySfx(upgradeClip);
    public void PlayFairyBoost() => PlaySfx(fairyBoostClip);

    public void PlaySfx(AudioClip clip, float volumeScale = 1f)
    {
        if (sfxSource == null || clip == null) return;

        sfxSource.pitch = 1f + UnityEngine.Random.Range(-sfxPitchJitter, sfxPitchJitter);
        sfxSource.PlayOneShot(clip, volumeScale);
        sfxSource.pitch = 1f;
    }
}