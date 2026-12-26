using System;
using System.Collections;
using Fusion;
using MyDefense.Battle.Combat;
using MyDefense.Shared.Contracts;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Local playback of accepted events. Snapshot recovery is intentionally silent.</summary>
    public sealed class BattleSoundscape : MonoBehaviour
    {
        private const string Path = "Battle/Presentation/Audio/";
        private BattleWaveStateAuthority _authority;
        private AudioSource _music, _boss, _sky;
        private readonly AudioClip[] _beds = new AudioClip[3];
        private string _map;
        private float _bossMix;
        private AudioSource _effects;
        private AudioClip _kidnap, _merge, _mutation, _wave;
        private readonly AudioSource[] _shots = new AudioSource[3];
        private readonly AudioClip[] _shotClips = new AudioClip[Enum.GetValues(typeof(BattleAttackCue.Timbre)).Length];
        private readonly BattleAttackSoundGate _attackGate = new();
        private readonly BattleAttackVoiceMix _mix = new();
        private NetworkRunner _attackRunner;
        private string _attackSession;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private bool _traceAttacks;
#endif
        private bool _ready;
        private int _lastWave = -1;

        public void Bind(BattleWaveStateAuthority authority)
        {
            BattleProjectileSpawner.PresentationCastAccepted -= OnCastAccepted;
            ResetShots();
            if (_authority != null)
            {
                _authority.KidnapApplied -= OnKidnap;
                _authority.InjectorApplied -= OnInjector;
                _authority.BoardChanged -= OnBoardChange;
                _authority.MutationApplied -= OnMutation;
            }
            _authority = authority;
            _lastWave = -1;
            if (_authority == null)
            {
                StopScore();
                if (_effects != null) _effects.Stop();
                return;
            }
            _authority.KidnapApplied += OnKidnap;
            _authority.InjectorApplied += OnInjector;
            _authority.BoardChanged += OnBoardChange;
            _authority.MutationApplied += OnMutation;
            BattleProjectileSpawner.PresentationCastAccepted += OnCastAccepted;
        }

        private IEnumerator Start()
        {
            _music = MakeSource("Battle music", true, .28f);
            _boss = MakeSource("Boss encounter", true, 0f);
            _sky = MakeSource("Planet atmosphere", true, .048f);
            _effects = MakeSource("Battle effects", false, .70f);
            for (int i = 0; i < _shots.Length; i++)
                _shots[i] = MakeSource("Unit attack " + (i + 1), false, 0f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _traceAttacks = Array.Exists(Environment.GetCommandLineArgs(),
                arg => string.Equals(arg, "-battlePresentationTrace", StringComparison.OrdinalIgnoreCase));
#endif
            OnApplicationFocus(Application.isFocused);
            string[] names = { "BattleLoop", "Kidnap", "Merge", "Mutation", "Wave",
                "BossLoop", "SkyDrift", "SkyStatic", "SkyRumble" };
            int firstShot = names.Length;
            Array.Resize(ref names, firstShot + _shotClips.Length);
            for (int i = 0; i < _shotClips.Length; i++)
                names[firstShot + i] = BattleAttackCue.ResourceName((BattleAttackCue.Timbre)i);
            var requests = new ResourceRequest[names.Length];
            for (int i = 0; i < requests.Length; i++)
                requests[i] = Resources.LoadAsync<AudioClip>(Path + names[i]);
            for (int i = 0; i < requests.Length; i++)
            {
                yield return requests[i];
                if (requests[i].asset == null)
                    Debug.LogWarning("[BattleAudio] Missing clip " + names[i]);
                if (i >= firstShot) _shotClips[i - firstShot] = requests[i].asset as AudioClip;
            }
            _music.clip = requests[0].asset as AudioClip;
            _kidnap = requests[1].asset as AudioClip;
            _merge = requests[2].asset as AudioClip;
            _mutation = requests[3].asset as AudioClip;
            _wave = requests[4].asset as AudioClip;
            _boss.clip = requests[5].asset as AudioClip;
            for (int i = 0; i < _beds.Length; i++) _beds[i] = requests[6 + i].asset as AudioClip;
            _ready = true;
        }

        private AudioSource MakeSource(string label, bool loop, float volume)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = volume;
            return source;
        }

        private void Update()
        {
            if (!_ready) return;
            if (_authority == null || !_authority.IsSpawnedForAccess || _authority.MatchState != MatchState.RUNNING)
            {
                StopScore();
                if (_attackRunner != null) ResetShots();
                _lastWave = -1;
                return;
            }
            string session = _authority.Executor?.PresentationSessionId;
            if (_authority.Runner != null && !string.IsNullOrEmpty(session)
                && (_attackRunner != _authority.Runner || _attackSession != session))
            {
                ResetShots();
                _attackRunner = _authority.Runner;
                _attackSession = session;
                _attackGate.Begin(_attackRunner.Tick.Raw);
            }
            UpdateScore(_authority.BossTimer.IsRunning, _authority.Executor?.RuntimeSession?.MapId);
            int wave = _authority.CurrentWave;
            if (_lastWave >= 0 && wave > _lastWave) Play(_wave);
            _lastWave = wave;
        }

        private void UpdateScore(bool boss, string map)
        {
            if (_map != map)
            {
                _map = map;
                _sky.Stop();
                var tone = BattlePlanetTone.Resolve(map);
                _sky.clip = tone.Index == 0 ? null : _beds[tone.Bed];
                _sky.pitch = tone.Pitch;
            }
            if (_sky.clip != null && !_sky.isPlaying) _sky.Play();
            if (_music.clip != null && !_music.isPlaying) _music.Play();
            // Keep the battle clock audible until the crossfade starts, including late joins.
            bool engage = boss && _boss.clip != null;
            if (engage && !_boss.isPlaying) _boss.Play();
            _bossMix = Mathf.MoveTowards(_bossMix, engage ? 1f : 0f, Time.unscaledDeltaTime / .85f);
            _music.volume = .28f * Mathf.Sqrt(1f - _bossMix);
            _boss.volume = .28f * Mathf.Sqrt(_bossMix);
            if (_bossMix <= 0f && _boss.isPlaying) _boss.Stop();
        }

        private void StopScore()
        {
            if (_music != null && _music.isPlaying) _music.Stop();
            if (_boss != null && _boss.isPlaying) _boss.Stop();
            if (_sky != null && _sky.isPlaying) _sky.Stop();
            _bossMix = 0;
            _map = null;
            if (_sky != null && _sky.clip != null) _sky.clip = null;
        }

        private void OnCastAccepted(BattleProjectileSpawner spawner, string session, ulong projectile, long attacker,
            long species, bool special, byte pattern, int launchTick)
        {
            if (!_ready || !isActiveAndEnabled || _attackRunner == null || spawner.Runner != _attackRunner
                || _authority == null || !_authority.IsSpawnedForAccess || _authority.MatchState != MatchState.RUNNING
                || session != _attackSession) return;
            if (!BattleAttackCue.TryResolve(species, special, pattern, out var cue)) return;
            if (_shotClips[(int)cue.Voice] != null)
                _mix.Offer(new BattleShotSound(projectile, attacker, species, special, pattern, launchTick, cue));
        }

        private void LateUpdate()
        {
            if (!_ready || _attackRunner == null || _authority == null || !_authority.IsSpawnedForAccess
                || _authority.MatchState != MatchState.RUNNING) return;
            float now = Time.unscaledTime;
            // Give skills the reserved voice first, then unused basic voices. A basic never uses the reserved voice.
            for (int i = _shots.Length - 1; i >= 0; i--)
            {
                if (!_shots[i].isPlaying) PlayNext(_shots[i], true, false, now);
            }
            int free = 0;
            for (int i = 0; i < _shots.Length - 1; i++)
                if (!_shots[i].isPlaying) free++;
            for (int i = 0; i < _shots.Length - 1; i++)
                if (!_shots[i].isPlaying && PlayNext(_shots[i], false, free == 1, now)) free--;
            _mix.EndFrame(now);
        }

        private bool PlayNext(AudioSource source, bool special, bool lastBasicVoice, float now)
        {
            while (_mix.TryTake(special, lastBasicVoice, now, out var shot))
            {
                if (!_attackGate.Accept(shot.Projectile, shot.Attacker, special, shot.Tick,
                        _attackRunner.Tick.Raw, _attackRunner.DeltaTime)) continue;
                source.clip = _shotClips[(int)shot.Cue.Voice];
                source.pitch = shot.Cue.Pitch;
                source.volume = shot.Cue.Volume;
                source.Play();
                _mix.Played(shot);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (_traceAttacks)
                    Debug.Log($"[BattleAudio] attack species={shot.Species} clip={source.clip.name} projectile={shot.Projectile} special={special} pattern={shot.Pattern} pitch={source.pitch:F2}");
#endif
                return true;
            }
            return false;
        }

        private void ResetShots()
        {
            _attackRunner = null;
            _attackSession = null;
            _mix.Reset();
            foreach (var voice in _shots)
                if (voice != null) voice.Stop();
        }

        private void OnDisable() { StopScore(); ResetShots(); }

        private void Play(AudioClip clip)
        {
            if (_effects != null && clip != null && isActiveAndEnabled) _effects.PlayOneShot(clip);
        }

        private void OnKidnap(int player, int slot, long id) => Play(_kidnap);
        private void OnInjector(int player, int slot, string mutation) => Play(_kidnap);
        private void OnMutation(int player, int source, int target, string type) => Play(_mutation);
        private void OnBoardChange(int player, int source, int target, bool merged, long result, byte grade)
        {
            if (merged && result > 0) Play(_merge);
        }

        private void OnApplicationFocus(bool focused)
        {
            // Two local Standalone peers should sound like one game on the same speakers.
            if (_music != null) _music.mute = !focused;
            if (_boss != null) _boss.mute = !focused;
            if (_sky != null) _sky.mute = !focused;
            if (_effects != null) _effects.mute = !focused;
            foreach (var shot in _shots)
                if (shot != null) shot.mute = !focused;
        }

        private void OnDestroy() => Bind(null);
    }
}
