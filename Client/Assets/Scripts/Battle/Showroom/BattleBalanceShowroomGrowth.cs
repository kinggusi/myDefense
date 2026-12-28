#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MyDefense.Auth;
using MyDefense.Battle.Presentation;
using UnityEngine;

namespace MyDefense.Battle.Showroom
{
    public sealed partial class BattleBalanceShowroom
    {
        private int _growthMaxLevel = 1;
        private long[] _growthMythicIds = Array.Empty<long>();
        private readonly Dictionary<string, GrowthSnapshot> _accountSnapshots = new();
        private GrowthCatalogs _sessionGrowth;

        // Frozen when building a new runner. Editing the inputs or refreshing a catalog
        // must never change units that spawn later in the current experiment.
        private sealed class GrowthCatalogs
        {
            public readonly BalanceLabPreview[] Players = new BalanceLabPreview[2];
            public BattleBalanceShowroomSettings Settings;
            public BalanceLabPreview LevelOne;
            public long[] Mythics;

            public BalanceLabPreview For(int player, long id)
            {
                var profile = Settings.Growth(player);
                if (!profile.IsAccount && Array.IndexOf(Mythics, id) >= 0 && !profile.Owns(id)) return LevelOne;
                return Players[player - 1];
            }
            public string Digest() => Hash128.Compute(LevelDigest(Players[0]) + "/" + LevelDigest(Players[1])
                + "/" + LevelDigest(LevelOne)).ToString();
        }

        private BalanceLabPreview GrowthCatalog(ShowroomGrowthProfile profile)
        {
            if (!profile.IsAccount) return Catalog(profile.level);
            return _accountSnapshots.TryGetValue(profile.accountDigest, out var snapshot)
                && snapshot.unlocked.SequenceEqual(profile.unlockedMythicIds) ? snapshot.catalog : null;
        }

        private bool GrowthChanged()
        {
            if (_sessionGrowth == null || _settings.serverPort != _appliedSettings.serverPort) return true;
            for (int p = 1; p <= 2; p++)
            {
                var next = _settings.Growth(p);
                var current = _appliedSettings.Growth(p);
                if (current.level != next.level || current.accountDigest != next.accountDigest
                    || !current.unlockedMythicIds.SequenceEqual(next.unlockedMythicIds)
                    || !ReferenceEquals(_sessionGrowth.Players[p - 1], GrowthCatalog(next))) return true;
            }
            return _sessionGrowth.LevelOne != null && !ReferenceEquals(_sessionGrowth.LevelOne, Catalog(1));
        }

        private bool TryGrowthCatalogs(BattleBalanceShowroomSettings settings, out GrowthCatalogs growth, out string error)
        {
            growth = null;
            error = null;
            if (!settings.useGrowthProfiles) return true;
            var data = new GrowthCatalogs { Settings = settings, Mythics = _growthMythicIds };
            for (int p = 1; p <= 2; p++)
            {
                var profile = settings.Growth(p);
                if (!profile.Valid(_growthMaxLevel, _growthMythicIds))
                { error = $"P{p} 성장 레벨·신화 ID를 확인하세요."; return false; }
                var catalog = GrowthCatalog(profile);
                if (catalog == null && (profile.IsAccount || settings.realRules || profile.level != 1))
                {
                    error = profile.IsAccount ? $"P{p} 계정 수치를 다시 불러오세요." : $"P{p} Lv.{profile.level} 서버 조회 필요";
                    return false;
                }
                data.Players[p - 1] = catalog;
                if (!profile.IsAccount && profile.unlockedMythicIds.Length < _growthMythicIds.Length)
                {
                    data.LevelOne = Catalog(1);
                    if (settings.realRules && data.LevelOne == null)
                    { error = "미해금 신화용 Lv.1 서버 수치를 조회하세요."; return false; }
                }
            }
            growth = data;
            return true;
        }

        public bool GrowthReady(out string error)
        {
            if (_canonical == null || _busy || _fetching) { error = "쇼룸 준비 또는 조회 중"; return false; }
            if (!_settings.Validate(out error)) return false;
            if (_settings.useGrowthProfiles) return TryGrowthCatalogs(_settings, out _, out error);
            if (HasLevel(_settings.accountLevel)) return true;
            error = "공통 레벨 서버 조회 필요";
            return false;
        }

        public bool FetchGrowthLevels()
        {
            if (_canonical == null || _busy || _fetching || !InputsValid()) return false;
            if (!_settings.Validate(out string error)) { _status = error; return false; }
            if (!_settings.useGrowthProfiles) { FetchLevel(); return _fetching; }
            StartCoroutine(FetchGrowthRoutine(_settings.Copy()));
            return true;
        }

        private IEnumerator FetchGrowthRoutine(BattleBalanceShowroomSettings requested)
        {
            _fetching = true;
            try
            {
                var levels = new SortedSet<int>();
                for (int p = 1; p <= 2; p++)
                {
                    var profile = requested.Growth(p);
                    if (!profile.Valid(_growthMaxLevel, _growthMythicIds))
                    { _status = $"P{p} 성장 레벨·신화 ID를 확인하세요."; yield break; }
                    if (profile.IsAccount)
                    {
                        if (GrowthCatalog(profile) == null)
                        {
                            yield return ReadGrowthAccount(profile, true);
                            if (GrowthCatalog(profile) == null) yield break;
                        }
                        continue;
                    }
                    levels.Add(profile.level);
                    if (profile.unlockedMythicIds.Length < _growthMythicIds.Length) levels.Add(1);
                }
                foreach (int level in levels)
                {
                    _status = $"P1·P2 공식 Lv.{level} 수치 조회 중";
                    yield return FetchLevelRoutine(level, requested.serverPort);
                    _fetching = true;
                    if (!HasLevel(level)) yield break;
                }
                _status = "P1·P2 수치 확인 완료 · 새 세션부터 적용";
            }
            finally { _fetching = false; }
        }

        [Serializable]
        private sealed class GrowthSnapshot
        {
            public BalanceLabPreview catalog;
            public long[] unlocked;
            public string Digest() => Hash128.Compute(JsonUtility.ToJson(this)).ToString();
        }

        // AccountAccess verifies this playerId against the authenticated principal.
        // Never accept an editable account name or keep the request URL in a preset.
        private static IEnumerator ReadSignedInGrowth(AuthSession session, Action<GrowthSnapshot> done)
        {
            int generation = session.Generation;
            AuthHttpResult response = null;
            string path = "/battle/entry/attack-snapshots?playerId=" +
                UnityEngine.Networking.UnityWebRequest.EscapeURL(session.User.username);
            yield return session.SendAccount(path, "GET", null, null, r => response = r);
            if (response?.Success != true || !session || AuthSession.Instance != session || !session.IsAuthenticated
                || generation != session.Generation) yield break;
            try
            {
                var raw = JsonUtility.FromJson<FusionKidnapBoardView.BattleAttackSnapshotCatalogJson>(response.Body);
                if (raw == null || raw.playerId != session.User.username || raw.aliens == null
                    || raw.aliens.Any(row => row == null) || raw.unlockedMythicIds == null) yield break;
                done(new GrowthSnapshot
                {
                    unlocked = raw.unlockedMythicIds.OrderBy(id => id).ToArray(),
                    catalog = new BalanceLabPreview
                    {
                        balanceVersion = raw.balanceVersion, contentHash = raw.contentHash,
                        aliens = raw.aliens.OrderBy(a => a.alienId).Select(a => new BalanceLabAlien
                        {
                            alienId = a.alienId, level = a.level, damage = a.damage,
                            attackRate = a.attackRate, range = a.range
                        }).ToArray()
                    }
                });
            }
            catch (ArgumentException) { /* Do not log a server response containing account data. */ }
        }

        private bool ValidGrowthSnapshot(GrowthSnapshot snapshot)
        {
            var data = snapshot?.catalog;
            return data?.aliens != null && data.balanceVersion == _canonical.Manifest.BalanceVersion
                && data.contentHash == _canonical.Manifest.ContentHash && snapshot.unlocked != null
                && snapshot.unlocked.Distinct().Count() == snapshot.unlocked.Length
                && snapshot.unlocked.All(id => _growthMythicIds.Contains(id))
                && HasExactAlienIds(data.aliens.Where(a => a != null).Select(a => a.alienId), _localLevelOne.Keys)
                && data.aliens.All(a => a != null && a.level >= 1 && a.level <= _growthMaxLevel
                    && ValidStats(a.damage, a.attackRate, a.range)
                    && (a.level == 1 || !_growthMythicIds.Contains(a.alienId) || snapshot.unlocked.Contains(a.alienId)));
        }

        private IEnumerator ReadGrowthAccount(ShowroomGrowthProfile profile, bool requireMatch)
        {
            _fetching = true;
            try
            {
                GrowthSnapshot snapshot = null;
                var auth = AuthSession.Instance;
                if (auth != null && auth.IsAuthenticated)
                    yield return ReadSignedInGrowth(auth, value => snapshot = value);
#if UNITY_EDITOR
                else snapshot = ReadLobbyTransfer();
#endif
                if (!ValidGrowthSnapshot(snapshot))
                { _status = "계정 수치 조회 실패 · 로그인한 로비에서 성장 데이터 전달 후 재시도하세요."; yield break; }
                var digest = snapshot.Digest();
                if (requireMatch && (profile.accountDigest != digest || !profile.unlockedMythicIds.SequenceEqual(snapshot.unlocked)))
                { _status = "저장된 성장 조건이 현재 계정 수치와 다릅니다."; yield break; }
                _accountSnapshots[digest] = snapshot;
                profile.unlockedMythicIds = (long[])snapshot.unlocked.Clone();
                profile.level = 1;
                profile.accountDigest = digest;
                _status = "유닛별 실제 레벨과 신화 해금 목록을 불러왔습니다. 새 세션부터 적용됩니다.";
            }
            finally { _fetching = requireMatch; }
        }

#if UNITY_EDITOR
        private static string TransferKey => "MyDefense.Showroom.Growth." + Hash128.Compute(Application.dataPath);

        [UnityEditor.MenuItem("MyDefense/Balance Lab/로그인 계정 성장 전달 (30분)")]
        private static void TransferLobbyGrowth()
        {
            var session = AuthSession.Instance;
            if (!Application.isPlaying || !session || !session.IsAuthenticated)
            { Debug.LogWarning("로그인한 로비를 Play 중일 때 실행하세요."); return; }
            ClearLobbyTransfer();
            session.StartCoroutine(TransferGrowth(session));
        }

        private static IEnumerator TransferGrowth(AuthSession session)
        {
            GrowthSnapshot snapshot = null;
            yield return ReadSignedInGrowth(session, value => snapshot = value);
            if (snapshot == null) { Debug.LogWarning("성장 데이터 조회 실패"); yield break; }
            UnityEditor.SessionState.SetString(TransferKey, JsonUtility.ToJson(snapshot));
            UnityEditor.SessionState.SetString(TransferKey + ".expiry", DateTime.UtcNow.AddMinutes(30).Ticks.ToString());
            Debug.Log("계정 식별자를 제외한 성장 수치가 30분간 준비됩니다. 쇼룸 → 성장 → 계정 불러오기를 선택하세요.");
        }

        [UnityEditor.MenuItem("MyDefense/Balance Lab/전달한 성장 데이터 삭제")]
        private static void ClearLobbyTransfer()
        {
            UnityEditor.SessionState.EraseString(TransferKey);
            UnityEditor.SessionState.EraseString(TransferKey + ".expiry");
        }

        private static GrowthSnapshot ReadLobbyTransfer()
        {
            if (!long.TryParse(UnityEditor.SessionState.GetString(TransferKey + ".expiry", ""), out long expiry)
                || DateTime.UtcNow.Ticks >= expiry) { ClearLobbyTransfer(); return null; }
            try { return JsonUtility.FromJson<GrowthSnapshot>(UnityEditor.SessionState.GetString(TransferKey, "")); }
            catch (ArgumentException) { ClearLobbyTransfer(); return null; }
        }
#endif
    }
}
#endif
