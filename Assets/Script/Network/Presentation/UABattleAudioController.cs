using FYP.UA.Presentation;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class UABattleAudioController : MonoBehaviour
{
    [SerializeField] private AudioClip battleMusic;
    [SerializeField] private AudioClip drawCardSound;
    [SerializeField] private AudioClip playCardSound;
    [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.25f;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.8f;
    [SerializeField, HideInInspector] private AudioSource bgmSource;
    [SerializeField, HideInInspector] private AudioSource sfxSource;

    internal AudioSource BgmSource => bgmSource;
    internal AudioSource SfxSource => sfxSource;
    internal int DrawPlayCount { get; private set; }
    internal int CardPlayCount { get; private set; }

    private void Awake() => EnsureSources();

    private void OnEnable()
    {
        EnsureSources();
        UASettings.BgmVolumeChanged += SetBgmVolume;
        UASettings.SfxVolumeChanged += SetSfxVolume;
        SetBgmVolume(UASettings.BgmVolume);
        SetSfxVolume(UASettings.SfxVolume);
        StartBattleMusic();
    }

    private void OnDisable()
    {
        UASettings.BgmVolumeChanged -= SetBgmVolume;
        UASettings.SfxVolumeChanged -= SetSfxVolume;
        if (bgmSource != null)
            bgmSource.Stop();
        if (sfxSource != null)
            sfxSource.Stop();
    }

    private void SetBgmVolume(float value) => bgmSource.volume = value;
    private void SetSfxVolume(float value) => sfxSource.volume = value;

    internal void ConfigureForTests(AudioClip music, AudioClip draw, AudioClip play)
    {
        battleMusic = music;
        drawCardSound = draw;
        playCardSound = play;
        EnsureSources();
    }

    internal void PlayCue(UACombatAnimationCue cue)
    {
        if (cue?.Type == UACombatAnimationCueType.Draw)
            PlayDraw();
        else if (cue?.Type == UACombatAnimationCueType.Entry)
            PlayCard();
    }

    internal void PlayDraw()
    {
        EnsureSources();
        if (drawCardSound == null)
            return;
        DrawPlayCount++;
        sfxSource.PlayOneShot(drawCardSound);
    }

    internal void PlayCard()
    {
        EnsureSources();
        if (playCardSound == null)
            return;
        CardPlayCount++;
        sfxSource.PlayOneShot(playCardSound);
    }

    internal void ResetPresentation()
    {
        DrawPlayCount = 0;
        CardPlayCount = 0;
    }

    private void EnsureSources()
    {
        if (bgmSource == null)
            bgmSource = gameObject.AddComponent<AudioSource>();
        if (sfxSource == null)
            sfxSource = gameObject.AddComponent<AudioSource>();
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;
        bgmSource.spatialBlend = 0f;
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
    }

    private void StartBattleMusic()
    {
        if (battleMusic == null || bgmSource.isPlaying &&
            bgmSource.clip == battleMusic)
            return;
        bgmSource.clip = battleMusic;
        bgmSource.Play();
    }
}
