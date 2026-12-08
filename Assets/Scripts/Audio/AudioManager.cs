using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Central place for every sound in the game. Gameplay code never holds AudioClips or AudioSources;
/// it calls a one-line macro instead, e.g. <c>AudioManager.Instance?.PlayShoot();</c>
///
/// Setup: put this on a prefab at Assets/Resources/AudioManager.prefab and drag clips in. It is
/// spawned automatically before the first scene loads (see Bootstrap), so it never needs to be
/// placed in a scene. If one is already in a scene, the duplicate destroys itself.
///
/// Adding a new sound:
///   1. add a [SerializeField] AudioClip (or AudioClip[] for variants) under the right header
///   2. add a one-line macro in the MACROS section
///   3. drag the clip onto the AudioManager prefab
///   4. call the macro from gameplay code
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private const string ResourcePath = "AudioManager";

    [Header("SFX VOICES")]
    [Tooltip("How many SFX can play at once. When all are busy, the oldest is cut off.")]
    [SerializeField, Min(1)] private int sfxVoiceCount = 16;
    [Tooltip("Random pitch range applied when a macro asks for pitch variation.")]
    [SerializeField] private Vector2 pitchVariation = new Vector2(0.95f, 1.05f);
    [Tooltip("Distance at which 3D sounds start to fade.")]
    [SerializeField] private float spatialMinDistance = 2f;
    [Tooltip("Distance at which 3D sounds become inaudible.")]
    [SerializeField] private float spatialMaxDistance = 40f;

    [Header("MUSIC")]
    [Tooltip("Scene that plays menu music. Every other scene plays gameplay music. Must match the scene's name exactly.")]
    [SerializeField] private string menuSceneName = "MainMenu";
    [SerializeField] private AudioClip menuMusic;
    [SerializeField] private AudioClip gameplayMusic;
    [SerializeField, Range(0f, 1f)] private float musicClipVolume = 0.5f;

    [Header("AMBIENCE")]
    [SerializeField] private AudioClip gameplayAmbience;
    [SerializeField, Range(0f, 1f)] private float ambienceClipVolume = 0.4f;

    [Header("PLAYER SFX")]
    [SerializeField] private AudioClip[] shootSFX;

    [Header("PROJECTILE SFX")]
    [SerializeField] private AudioClip[] projectileImpactSFX;

    [Header("ROOM SFX")]
    [Tooltip("Plays when the player walks into an uncleared room and its doors lock")]
    [SerializeField] private AudioClip roomLockSFX;
    [Tooltip("Plays when a fought-through room's doors unlock, after the tarot card is picked or skipped")]
    [SerializeField] private AudioClip roomUnlockSFX;

    [Header("PICKUP SFX")]
    [Tooltip("Plays when the player picks up a health vial")]
    [SerializeField] private AudioClip healthPickupSFX;
    [Tooltip("Plays when the player picks up a potion")]
    [SerializeField] private AudioClip potionPickupSFX;

    [Header("TAROT SFX")]
    [Tooltip("Jingle that plays when the tarot card reward screen opens after clearing a room")]
    [SerializeField] private AudioClip cardRewardSFX;

    // per-category settings volumes (0-1), multiplied with each clip's own volume
    private float _sfxVolume = 1f;
    private float _musicVolume = 1f;
    private float _ambienceVolume = 1f;

    private AudioSource _musicSource;
    private AudioSource _ambienceSource;
    private AudioSource[] _sfxVoices;
    private int _nextVoice;

    // ------------------------------------- Lifecycle -------------------------------------------//

    /// <summary>
    /// Spawns the AudioManager prefab from Resources before any scene loads, so every scene
    /// (including ticket/test scenes that skip the boot scene) has one.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null)
            return;

        AudioManager prefab = Resources.Load<AudioManager>(ResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning($"[AudioManager] No prefab at Resources/{ResourcePath}. Audio macros will do nothing.");
            return;
        }
        Instantiate(prefab).name = "AudioManager";
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        _musicSource = CreateLoopSource("Music");
        _ambienceSource = CreateLoopSource("Ambience");

        _sfxVoices = new AudioSource[sfxVoiceCount];
        for (int i = 0; i < sfxVoiceCount; i++)
        {
            _sfxVoices[i] = CreateSource($"SFX Voice {i}");
        }

        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        Instance = null;
    }

    /// <summary>
    /// Picks the music for each newly loaded scene: menu music in the menu scene, gameplay music
    /// everywhere else. Runs for the first scene too. PlayMusic ignores a track that is already
    /// playing, so moving between gameplay scenes doesn't restart the song.
    /// </summary>
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // additive scenes (e.g. extra rooms) load on top of the current one; keep its music
        if (mode == LoadSceneMode.Additive)
            return;

        if (scene.name == menuSceneName)
        {
            PlayMenuMusic();
        }
        else
        {
            PlayGameplayMusic();
        }
    }

    // ------------------------------------- MACROS -------------------------------------------//
    // One-liners gameplay code calls. Keep tuning (volume, pitch) here, not at call sites.

    // music / ambience
    public void PlayMenuMusic() => PlayMusic(menuMusic);
    public void PlayGameplayMusic() => PlayMusic(gameplayMusic);
    public void PlayGameplayAmbience() => PlayAmbience(gameplayAmbience);

    // player
    public void PlayShoot() => PlayRandomSFX(shootSFX);

    // projectiles
    public void PlayProjectileImpact(Vector3 position) => PlayRandomSFXAt(projectileImpactSFX, position);

    // rooms
    public void PlayRoomLock() => PlaySFX(roomLockSFX);
    public void PlayRoomUnlock() => PlaySFX(roomUnlockSFX);

    // pickups
    public void PlayHealthPickup() => PlaySFX(healthPickupSFX);
    public void PlayPotionPickup() => PlaySFX(potionPickupSFX);

    // tarot (no pitch variation: it's a melody, and detuning it sounds wrong)
    public void PlayCardReward() => PlaySFX(cardRewardSFX, 1f, false);

    // ------------------------------------- SFX -------------------------------------------//

    /// <summary>
    /// Plays a non-positional (2D) sound, e.g. UI or the player's own sounds.
    /// </summary>
    public void PlaySFX(AudioClip clip, float volume = 1f, bool randomizePitch = true)
    {
        if (clip == null)
            return;

        AudioSource voice = NextVoice();
        voice.spatialBlend = 0f;
        voice.transform.localPosition = Vector3.zero;
        Play(voice, clip, volume, randomizePitch);
    }

    /// <summary>
    /// Plays a positional (3D) sound at a world position, e.g. impacts or enemy attacks.
    /// Safe to call right before the source object is disabled/pooled, since the sound plays
    /// on the AudioManager's own voices.
    /// </summary>
    public void PlaySFXAt(AudioClip clip, Vector3 position, float volume = 1f, bool randomizePitch = true)
    {
        if (clip == null)
            return;

        AudioSource voice = NextVoice();
        voice.spatialBlend = 1f;
        voice.transform.position = position;
        Play(voice, clip, volume, randomizePitch);
    }

    /// <summary>Plays a random clip from a set of variants (2D).</summary>
    public void PlayRandomSFX(AudioClip[] clips, float volume = 1f, bool randomizePitch = true)
    {
        PlaySFX(PickRandom(clips), volume, randomizePitch);
    }

    /// <summary>Plays a random clip from a set of variants at a world position (3D).</summary>
    public void PlayRandomSFXAt(AudioClip[] clips, Vector3 position, float volume = 1f, bool randomizePitch = true)
    {
        PlaySFXAt(PickRandom(clips), position, volume, randomizePitch);
    }

    // ------------------------------------- Music / Ambience -------------------------------------------//

    /// <summary>
    /// Starts a looping music track. Does nothing if that track is already playing, so calling
    /// it again on scene load won't restart the song.
    /// </summary>
    public void PlayMusic(AudioClip clip) => PlayLoop(_musicSource, clip, musicClipVolume * _musicVolume);

    /// <summary>Starts a looping ambience track. Does nothing if it is already playing.</summary>
    public void PlayAmbience(AudioClip clip) => PlayLoop(_ambienceSource, clip, ambienceClipVolume * _ambienceVolume);

    public void StopMusic() => _musicSource?.Stop();
    public void StopAmbience() => _ambienceSource?.Stop();

    // ------------------------------------- Settings -------------------------------------------//

    public float SFXVolume => _sfxVolume;
    public float MusicVolume => _musicVolume;
    public float AmbienceVolume => _ambienceVolume;

    /// <summary>Sets the SFX category volume (0-1). Applies to sounds played after this call.</summary>
    public void SetSFXVolume(float volume) => _sfxVolume = Mathf.Clamp01(volume);

    /// <summary>Sets the music category volume (0-1). Applies immediately.</summary>
    public void SetMusicVolume(float volume)
    {
        _musicVolume = Mathf.Clamp01(volume);
        if (_musicSource != null)
            _musicSource.volume = musicClipVolume * _musicVolume;
    }

    /// <summary>Sets the ambience category volume (0-1). Applies immediately.</summary>
    public void SetAmbienceVolume(float volume)
    {
        _ambienceVolume = Mathf.Clamp01(volume);
        if (_ambienceSource != null)
            _ambienceSource.volume = ambienceClipVolume * _ambienceVolume;
    }

    // ------------------------------------- Helpers -------------------------------------------//

    private void Play(AudioSource voice, AudioClip clip, float volume, bool randomizePitch)
    {
        voice.Stop();
        voice.clip = clip;
        voice.volume = Mathf.Clamp01(volume * _sfxVolume);
        voice.pitch = randomizePitch ? Random.Range(pitchVariation.x, pitchVariation.y) : 1f;
        voice.Play();
    }

    private static void PlayLoop(AudioSource source, AudioClip clip, float volume)
    {
        if (source == null || clip == null)
            return;

        source.volume = volume;
        if (source.clip == clip && source.isPlaying)
            return;

        source.clip = clip;
        source.Play();
    }

    /// <summary>
    /// Returns a free voice, or the least recently started one if all are busy. Each voice has
    /// its own pitch, so pitch variation on one sound never affects another.
    /// </summary>
    private AudioSource NextVoice()
    {
        for (int i = 0; i < _sfxVoices.Length; i++)
        {
            AudioSource candidate = _sfxVoices[(_nextVoice + i) % _sfxVoices.Length];
            if (!candidate.isPlaying)
            {
                _nextVoice = (_nextVoice + i + 1) % _sfxVoices.Length;
                return candidate;
            }
        }

        AudioSource oldest = _sfxVoices[_nextVoice];
        _nextVoice = (_nextVoice + 1) % _sfxVoices.Length;
        return oldest;
    }

    private static AudioClip PickRandom(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0)
            return null;
        return clips[Random.Range(0, clips.Length)];
    }

    private AudioSource CreateLoopSource(string sourceName)
    {
        AudioSource source = CreateSource(sourceName);
        source.loop = true;
        source.spatialBlend = 0f;
        return source;
    }

    private AudioSource CreateSource(string sourceName)
    {
        GameObject child = new GameObject(sourceName);
        child.transform.SetParent(transform, false);

        AudioSource source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = spatialMinDistance;
        source.maxDistance = spatialMaxDistance;
        return source;
    }
}
