using System;
using System.Collections.Generic;
using UnityEngine;

namespace KuutabiOpenWorld
{
    /// <summary>主人公の動きの状態。42モーション版の全クリップに対応する。</summary>
    public enum HeroState
    {
        Idle,
        Walk,
        Run,
        Swim,
        Hover,
        Crawl,
        Dance,
        Sleep,
        Sit,
        Guard,
        Jump,
        Turn,
        Dodge,
        Roll,
        Roar,
        Attack,
        Skill,
        Hit,
        Stagger,
        Death,
        Victory,
        Summon,
        Eat,
        Stomp,
        Bite,
        Bow,
        Throw,
        Spin,
        HeavySlam,
        Uppercut,
        DoublePunch,
        Kick,
        Headbutt,
        ChargeTackle,
        Breath,
        BeamCharge,
        GroundPound,
        ClawSwipe,
        LeapAttack,
        Counter,
        Enrage,
        Grab,
    }

    /// <summary>クリップ1件の情報。長さとループ可否は実測（CLIPS-42.md）に基づく。</summary>
    public struct ClipInfo
    {
        public readonly string ClipName;
        public readonly float DurationSeconds;
        public readonly bool Loop;

        public ClipInfo(string clipName, float durationSeconds, bool loop)
        {
            ClipName = clipName;
            DurationSeconds = durationSeconds;
            Loop = loop;
        }
    }

    /// <summary>
    /// クリップ名と状態名の対応表（CONVENTIONS.md）。
    /// 42クリップ全部を登録する。素材を差し替えたら、まずここを確認・更新する。
    /// 全クリップその場モーション（root/hipsの水平移動なし）なので、移動はUnity側で行う。
    /// ループ可否は実測判断で、全ノードの姿勢一致までは未確認。
    /// </summary>
    public static class ClipMap
    {
        private static readonly Dictionary<HeroState, ClipInfo> Table =
            new Dictionary<HeroState, ClipInfo>
            {
                { HeroState.Idle, new ClipInfo("idle", 2.40f, true) },
                { HeroState.Walk, new ClipInfo("walk", 1.20f, true) },
                { HeroState.Run, new ClipInfo("run", 0.70f, true) },
                { HeroState.Swim, new ClipInfo("swim", 1.60f, true) },
                { HeroState.Hover, new ClipInfo("hover", 2.00f, true) },
                { HeroState.Crawl, new ClipInfo("crawl", 1.40f, true) },
                { HeroState.Dance, new ClipInfo("dance", 2.00f, false) }, // 開始・終了の回転差が最大約137.5度ありループ継ぎ目が跳ねるため一回再生扱い（QA実測）
                { HeroState.Sleep, new ClipInfo("sleep", 3.00f, true) },
                { HeroState.Sit, new ClipInfo("sit", 2.00f, false) },
                { HeroState.Guard, new ClipInfo("guard", 1.00f, false) },
                { HeroState.Jump, new ClipInfo("jump", 0.90f, false) },
                { HeroState.Turn, new ClipInfo("turn", 0.80f, false) },
                { HeroState.Dodge, new ClipInfo("dodge", 0.80f, false) },
                { HeroState.Roll, new ClipInfo("roll", 1.00f, false) },
                { HeroState.Roar, new ClipInfo("roar", 1.60f, false) },
                { HeroState.Attack, new ClipInfo("attack", 1.20f, false) },
                { HeroState.Skill, new ClipInfo("skill", 2.00f, false) },
                { HeroState.Hit, new ClipInfo("hit", 0.50f, false) },
                { HeroState.Stagger, new ClipInfo("stagger", 1.20f, false) },
                { HeroState.Death, new ClipInfo("death", 1.50f, false) },
                { HeroState.Victory, new ClipInfo("victory", 1.80f, false) },
                { HeroState.Summon, new ClipInfo("summon", 2.00f, false) },
                { HeroState.Eat, new ClipInfo("eat", 1.40f, false) },
                { HeroState.Stomp, new ClipInfo("stomp", 1.20f, false) },
                { HeroState.Bite, new ClipInfo("bite", 1.00f, false) },
                { HeroState.Bow, new ClipInfo("bow", 1.60f, false) },
                { HeroState.Throw, new ClipInfo("throw", 1.20f, false) },
                { HeroState.Spin, new ClipInfo("spin", 1.20f, false) },
                { HeroState.HeavySlam, new ClipInfo("heavy_slam", 1.60f, false) },
                { HeroState.Uppercut, new ClipInfo("uppercut", 1.10f, false) },
                { HeroState.DoublePunch, new ClipInfo("double_punch", 1.20f, false) },
                { HeroState.Kick, new ClipInfo("kick", 1.10f, false) },
                { HeroState.Headbutt, new ClipInfo("headbutt", 1.20f, false) },
                { HeroState.ChargeTackle, new ClipInfo("charge_tackle", 1.40f, false) },
                { HeroState.Breath, new ClipInfo("breath", 1.80f, false) },
                { HeroState.BeamCharge, new ClipInfo("beam_charge", 2.00f, false) },
                { HeroState.GroundPound, new ClipInfo("ground_pound", 1.40f, false) },
                { HeroState.ClawSwipe, new ClipInfo("claw_swipe", 1.00f, false) },
                { HeroState.LeapAttack, new ClipInfo("leap_attack", 1.30f, false) },
                { HeroState.Counter, new ClipInfo("counter", 1.20f, false) },
                { HeroState.Enrage, new ClipInfo("enrage", 1.80f, false) },
                { HeroState.Grab, new ClipInfo("grab", 1.40f, false) },
            };

        // 素材側クリップ名の別名候補（名前が変わった場合の保険。優先順）
        private static readonly Dictionary<HeroState, string[]> Aliases =
            new Dictionary<HeroState, string[]>
            {
                { HeroState.Walk, new[] { "walking" } },
                { HeroState.Run, new[] { "running", "dash" } },
            };

        public static ClipInfo Info(HeroState state)
        {
            ClipInfo info;
            return Table.TryGetValue(state, out info) ? info : new ClipInfo("", 0f, false);
        }

        public static bool IsLoop(HeroState state)
        {
            return Info(state).Loop;
        }

        public static IEnumerable<HeroState> AllStates
        {
            get { return Table.Keys; }
        }

        /// <summary>クリップ一覧から状態に対応するものを探す。完全一致を優先し、次に部分一致。</summary>
        public static AnimationClip FindClip(IEnumerable<AnimationClip> clips, HeroState state)
        {
            if (clips == null) return null;
            var list = new List<AnimationClip>();
            foreach (var clip in clips)
            {
                if (clip != null) list.Add(clip);
            }

            var candidates = new List<string> { Info(state).ClipName };
            string[] aliases;
            if (Aliases.TryGetValue(state, out aliases)) candidates.AddRange(aliases);

            foreach (var candidate in candidates)
            {
                if (string.IsNullOrEmpty(candidate)) continue;
                foreach (var clip in list)
                {
                    if (string.Equals(clip.name, candidate, StringComparison.OrdinalIgnoreCase))
                        return clip;
                }
            }

            foreach (var candidate in candidates)
            {
                if (string.IsNullOrEmpty(candidate)) continue;
                foreach (var clip in list)
                {
                    if (clip.name.IndexOf(candidate, StringComparison.OrdinalIgnoreCase) >= 0)
                        return clip;
                }
            }

            return null;
        }
    }
}
