using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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
    [Tooltip("Tracks gameplay scenes pick from at random. Add several for variety.")]
    [SerializeField] private AudioClip[] gameplayPlaylist;
    [SerializeField, Range(0f, 1f)] private float musicClipVolume = 0.5f;
    [Tooltip("Seconds to fade from one music track to the next. 0 cuts instantly.")]
    [SerializeField, Min(0f)] private float musicCrossfadeSeconds = 1.5f;
    [Tooltip("Seconds the music takes to fade out when the player dies. 0 cuts instantly.")]
    [SerializeField, Min(0f)] private float deathMusicFadeSeconds = 0.75f;
    [Tooltip("Chance (0-1) that entering a new room switches to a different track. 1 = every room, 0 = never.")]
    [SerializeField, Range(0f, 1f)] private float musicChangeChance = 0.35f;

    [Header("AMBIENCE")]
    [Tooltip("Ambience beds gameplay picks from at random.")]
    [SerializeField] private AudioClip[] ambiencePool;
    [SerializeField, Range(0f, 1f)] private float ambienceClipVolume = 0.4f;
    [Tooltip("Seconds to fade from one ambience bed to the next. 0 cuts instantly.")]
    [SerializeField, Min(0f)] private float ambienceCrossfadeSeconds = 3f;
    [Tooltip("Chance (0-1) that entering a new room switches to a different ambience bed. 1 = every room, 0 = never.")]
    [SerializeField, Range(0f, 1f)] private float ambienceChangeChance = 0.5f;

    [Header("PLAYER SFX")]
    [SerializeField] private AudioClip[] shootSFX;
    [Tooltip("Variants picked at random when the player takes damage (but survives)")]
    [SerializeField] private AudioClip[] playerHurtSFX;
    [Tooltip("Minimum seconds between hurt sounds, so rapid hits don't stack into noise")]
    [SerializeField, Min(0f)] private float playerHurtCooldown = 0.1f;
    [Tooltip("Plays when the player lands after being in the air")]
    [SerializeField] private AudioClip landSFX;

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

    [Header("GAME SFX")]
    [Tooltip("Plays when the player's health reaches 0")]
    [SerializeField] private AudioClip gameOverSFX;
    [Tooltip("Plays once, the first time the main menu opens. Menu music waits for it to finish.")]
    [SerializeField] private AudioClip startUpSFX;
    [Tooltip("Plays when the player clears every room on the floor and wins")]
    [SerializeField] private AudioClip winSFX;

    [Header("UI SFX")]
    [Tooltip("Plays when any UI button is clicked. Hooked up automatically on every scene load.")]
    [SerializeField] private AudioClip uiClickSFX;
    [Tooltip("Plays when the mouse moves onto an interactable UI button")]
    [SerializeField] private AudioClip uiHoverSFX;

    [Header("TAROT SFX")]
    [Tooltip("Jingle that plays when the tarot card reward screen opens after clearing a room")]
    [SerializeField] private AudioClip cardRewardSFX;

    // per-category settings volumes (0-1), multiplied with each clip's own volume
    private float _sfxVolume = 1f;
    private float _musicVolume = 1f;
    private float _ambienceVolume = 1f;

    private LoopChannel _music;
    private LoopChannel _ambience;
    private AudioSource[] _sfxVoices;
    private int _nextVoice;

    // UI sounds get their own source that ignores AudioListener.pause, so buttons still click
    // in the pause menu
    private AudioSource _uiSource;
    private float _lastHurtTime = float.NegativeInfinity;
    private bool _playedStartUp;
    private Coroutine _delayedMenuMusic;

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

        _music = new LoopChannel(CreateLoopSource("Music A"), CreateLoopSource("Music B"));
        _ambience = new LoopChannel(CreateLoopSource("Ambience A"), CreateLoopSource("Ambience B"));

        _sfxVoices = new AudioSource[sfxVoiceCount];
        for (int i = 0; i < sfxVoiceCount; i++)
        {
            _sfxVoices[i] = CreateSource($"SFX Voice {i}");
        }

        _uiSource = CreateSource("UI");
        _uiSource.spatialBlend = 0f;
        _uiSource.ignoreListenerPause = true;

        SceneManager.sceneLoaded += HandleSceneLoaded;
        GameManager.OnRoomEntered += HandleRoomEntered;
    }

    /// <summary>
    /// Advances music/ambience crossfades. Uses unscaled time so fades still finish while the game
    /// is paused (timeScale 0), e.g. on the tarot reward screen.
    /// </summary>
    private void Update()
    {
        _music?.Tick(Time.unscaledDeltaTime);
        _ambience?.Tick(Time.unscaledDeltaTime);
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        GameManager.OnRoomEntered -= HandleRoomEntered;
        Instance = null;
    }

    /// <summary>
    /// Picks the music for each newly loaded scene: menu music (and no ambience) in the menu scene,
    /// gameplay music and ambience everywhere else. Runs for the first scene too. A track from the
    /// right pool that is already playing keeps going, so moving between gameplay scenes doesn't
    /// restart the song.
    /// </summary>
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachUISounds();

        // additive scenes (e.g. extra rooms) load on top of the current one; keep its music
        if (mode == LoadSceneMode.Additive)
            return;

        if (_delayedMenuMusic != null)
        {
            StopCoroutine(_delayedMenuMusic);
            _delayedMenuMusic = null;
        }

        if (scene.name == menuSceneName)
        {
            StopAmbience();
            if (!_playedStartUp && startUpSFX != null)
            {
                // first time on the menu: play the start-up sound, then bring the menu music in
                // as it ends
                _playedStartUp = true;
                StopMusic();
                PlaySFX(startUpSFX, 1f, false);
                float delay = Mathf.Max(0f, startUpSFX.length - musicCrossfadeSeconds);
                _delayedMenuMusic = StartCoroutine(PlayMenuMusicAfter(delay));
            }
            else
            {
                PlayMenuMusic();
            }
        }
        else
        {
            PlayGameplayMusic();
            PlayGameplayAmbience();
        }
    }

    private IEnumerator PlayMenuMusicAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        _delayedMenuMusic = null;
        PlayMenuMusic();
    }

    /// <summary>
    /// Gives every Button in the loaded scenes (including inactive ones, e.g. the pause menu)
    /// click and hover sounds. Buttons that already have them are skipped, so this is safe to run
    /// on every scene load. Buttons instantiated later at runtime need a UIButtonSound added by hand.
    /// </summary>
    private static void AttachUISounds()
    {
        foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (button.GetComponent<UIButtonSound>() == null)
                button.gameObject.AddComponent<UIButtonSound>();
        }
    }

    /// <summary>
    /// When the player enters a new room, may switch to a different random gameplay track and/or
    /// ambience bed, each rolled separately against its change chance. OnRoomEntered only fires on
    /// a room's first entry, so backtracking through a room doesn't reshuffle.
    /// </summary>
    private void HandleRoomEntered()
    {
        if (Roll(musicChangeChance))
            ShuffleGameplayMusic();
        if (Roll(ambienceChangeChance))
            ShuffleGameplayAmbience();
    }

    // Random.value can return exactly 1, so 1 is special-cased to mean "always"
    private static bool Roll(float chance) => chance >= 1f || Random.value < chance;

    // ------------------------------------- MACROS -------------------------------------------//
    // One-liners gameplay code calls. Keep tuning (volume, pitch) here, not at call sites.

    // music / ambience
    public void PlayMenuMusic() => PlayMusic(menuMusic);
    public void PlayGameplayMusic() => PlayFromPool(_music, gameplayPlaylist, PlayMusic);
    public void PlayGameplayAmbience() => PlayFromPool(_ambience, ambiencePool, PlayAmbience);

    // switch to a different random clip from the pool (stays put if the pool has only one)
    public void ShuffleGameplayMusic() => PlayMusic(PickRandomExcept(gameplayPlaylist, _music?.Clip));
    public void ShuffleGameplayAmbience() => PlayAmbience(PickRandomExcept(ambiencePool, _ambience?.Clip));

    // player
    public void PlayShoot() => PlayRandomSFX(shootSFX);
    public void PlayLand() => PlaySFX(landSFX);

    /// <summary>Plays a random hurt sound, at most once per playerHurtCooldown.</summary>
    public void PlayPlayerHurt()
    {
        if (Time.unscaledTime - _lastHurtTime < playerHurtCooldown)
            return;
        _lastHurtTime = Time.unscaledTime;
        PlayRandomSFX(playerHurtSFX);
    }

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

    // game
    public void PlayGameOver() => PlaySFX(gameOverSFX, 1f, false);
    public void PlayWin() => PlaySFX(winSFX, 1f, false);

    // UI (plays even while the game is paused)
    public void PlayUIClick() => PlayUI(uiClickSFX);
    public void PlayUIHover() => PlayUI(uiHoverSFX);

    private void PlayUI(AudioClip clip)
    {
        if (clip != null && _uiSource != null)
            _uiSource.PlayOneShot(clip, _sfxVolume);
    }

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
    /// Crossfades to a looping music track. Does nothing if that track is already playing, so
    /// calling it again on scene load won't restart the song.
    /// </summary>
    public void PlayMusic(AudioClip clip) =>
        _music?.Play(clip, musicClipVolume * _musicVolume, musicCrossfadeSeconds);

    /// <summary>Crossfades to a looping ambience track. Does nothing if it is already playing.</summary>
    public void PlayAmbience(AudioClip clip) =>
        _ambience?.Play(clip, ambienceClipVolume * _ambienceVolume, ambienceCrossfadeSeconds);

    /// <summary>
    /// Plays a random clip from a pool on a loop source. If the source is already playing a clip
    /// from that pool, it keeps going, so moving between gameplay scenes doesn't reshuffle the song.
    /// </summary>
    private static void PlayFromPool(LoopChannel channel, AudioClip[] pool, System.Action<AudioClip> play)
    {
        if (channel == null || pool == null || pool.Length == 0)
            return;

        if (channel.Clip != null && System.Array.IndexOf(pool, channel.Clip) >= 0)
        {
            play(channel.Clip); // refreshes volume, doesn't restart
            return;
        }

        play(PickRandom(pool));
    }

    public void StopMusic() => _music?.Stop();
    public void StopAmbience() => _ambience?.Stop();

    /// <summary>
    /// Fades the current music track out to silence, e.g. on player death. SFX are untouched, so
    /// the game-over sound still plays. The next scene load starts music again as usual.
    /// </summary>
    public void FadeOutMusic() => _music?.FadeOut(deathMusicFadeSeconds);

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
        _music?.SetVolume(musicClipVolume * _musicVolume);
    }

    /// <summary>Sets the ambience category volume (0-1). Applies immediately.</summary>
    public void SetAmbienceVolume(float volume)
    {
        _ambienceVolume = Mathf.Clamp01(volume);
        _ambience?.SetVolume(ambienceClipVolume * _ambienceVolume);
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

    /// <summary>
    /// Picks a random clip that isn't <paramref name="current"/>, so a shuffle always changes
    /// the song. Falls back to <paramref name="current"/> if it's the only usable clip.
    /// </summary>
    private static AudioClip PickRandomExcept(AudioClip[] clips, AudioClip current)
    {
        if (clips == null || clips.Length == 0)
            return null;

        int candidates = 0;
        foreach (AudioClip clip in clips)
        {
            if (clip != null && clip != current)
                candidates++;
        }
        if (candidates == 0)
            return current;

        int pick = Random.Range(0, candidates);
        foreach (AudioClip clip in clips)
        {
            if (clip == null || clip == current)
                continue;
            if (pick-- == 0)
                return clip;
        }
        return current;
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

    // ------------------------------------- Crossfading -------------------------------------------//

    /// <summary>
    /// A looping track (music or ambience) played on two AudioSources so a new clip can fade in
    /// on one while the old clip fades out on the other.
    /// </summary>
    private class LoopChannel
    {
        private readonly AudioSource[] _sources;
        private int _active;          // index of the source playing the current clip
        private float _volume;        // target volume of the current clip (clip volume * setting)
        private float _fadeDuration;
        private float _fadeProgress = 1f; // 0 = fade just started, 1 = done
        private float _outStartVolume;    // volume the outgoing source fades down from

        public LoopChannel(AudioSource a, AudioSource b)
        {
            _sources = new[] { a, b };
        }

        private AudioSource Active => _sources[_active];
        private AudioSource Inactive => _sources[1 - _active];

        /// <summary>The clip currently playing (or fading in), or null if silent.</summary>
        public AudioClip Clip => Active.isPlaying ? Active.clip : null;

        /// <summary>
        /// Fades to <paramref name="clip"/> over <paramref name="fadeSeconds"/>. If it's already the
        /// current clip, only the volume is updated. If a fade is mid-way, the clip that was already
        /// fading out is cut and the one fading in starts fading out from where it is.
        /// </summary>
        public void Play(AudioClip clip, float volume, float fadeSeconds)
        {
            if (clip == null)
                return;

            _volume = volume;
            if (Clip == clip)
            {
                if (_fadeProgress >= 1f)
                    Active.volume = volume;
                return;
            }

            AudioSource outgoing = Active;
            _active = 1 - _active;
            AudioSource incoming = Active;

            _outStartVolume = outgoing.isPlaying ? outgoing.volume : 0f;
            incoming.Stop();
            incoming.clip = clip;

            if (fadeSeconds <= 0f)
            {
                outgoing.Stop();
                incoming.volume = volume;
                _fadeProgress = 1f;
            }
            else
            {
                incoming.volume = 0f;
                _fadeDuration = fadeSeconds;
                _fadeProgress = 0f;
            }
            incoming.Play();
        }

        /// <summary>Changes the current clip's volume (e.g. from the settings slider).</summary>
        public void SetVolume(float volume)
        {
            _volume = volume;
            if (_fadeProgress >= 1f)
                Active.volume = volume;
            else
                _outStartVolume = Mathf.Min(_outStartVolume, volume);
        }

        /// <summary>
        /// Fades whatever is playing down to silence over <paramref name="fadeSeconds"/>. The
        /// current source becomes the outgoing one, so Tick fades it out; the other source is left
        /// stopped, so Clip reads null afterwards and the next Play starts a track normally.
        /// </summary>
        public void FadeOut(float fadeSeconds)
        {
            if (!Active.isPlaying)
                return;

            if (fadeSeconds <= 0f)
            {
                Stop();
                return;
            }

            _outStartVolume = Active.volume;
            _active = 1 - _active;
            Active.Stop();
            Active.volume = 0f;
            _fadeDuration = fadeSeconds;
            _fadeProgress = 0f;
        }

        /// <summary>Stops both sources immediately.</summary>
        public void Stop()
        {
            _sources[0].Stop();
            _sources[1].Stop();
            _fadeProgress = 1f;
        }

        /// <summary>Moves an in-progress fade forward by <paramref name="deltaTime"/> seconds.</summary>
        public void Tick(float deltaTime)
        {
            if (_fadeProgress >= 1f)
                return;

            _fadeProgress = Mathf.Clamp01(_fadeProgress + deltaTime / _fadeDuration);
            Active.volume = _volume * _fadeProgress;
            Inactive.volume = _outStartVolume * (1f - _fadeProgress);

            if (_fadeProgress >= 1f)
                Inactive.Stop();
        }
    }
}
