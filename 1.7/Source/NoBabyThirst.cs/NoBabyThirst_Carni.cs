using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CarniFix
{
    /// <summary>
    /// Harmony のパッチを適用する。
    /// このmod側で既に PatchAll を呼んでいる場合は、このクラスは不要(削除してよい)。
    /// </summary>
    [StaticConstructorOnStartup]
    public static class NoBabyThirstPatcher
    {
        static NoBabyThirstPatcher()
        {
            new Harmony("carni.nobabythirst").PatchAll(typeof(NoBabyThirstPatcher).Assembly);
        }
    }

    /// <summary>
    /// Dubs Bad Hygiene の「渇き」(DBHThirst)と「膀胱」(Bladder)を、
    /// CarniBaby 段階のポーンには持たせない。「衛生」(Hygiene)はそのまま。
    /// 対象はこのライフステージを使う種族の赤ん坊だけで、他の種族や子供・大人には影響しない。
    /// Pawn_NeedsTracker.ShouldHaveNeed は、ポーンが各欲求を持つべきかを判定するバニラのメソッド。
    /// false を返すと、その欲求は(既にあっても)次の更新で取り除かれる。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_NeedsTracker), "ShouldHaveNeed")]
    public static class Patch_ShouldHaveNeed_NoBabyThirst
    {
        // 赤ん坊に持たせない欲求(NeedDefのdefName)。増やしたいときはここに足す。
        private static readonly HashSet<string> HiddenNeedDefNames = new HashSet<string>
        {
            "DBHThirst",
            "Bladder"
        };

        // 上の欲求を持たせないライフステージ。増やしたいときはここに足す。
        private static readonly HashSet<string> BabyLifeStageDefNames = new HashSet<string>
        {
            "CarniBaby"
        };

        // ___pawn は Pawn_NeedsTracker の private フィールド pawn をHarmonyが渡してくれる記法
        public static void Postfix(NeedDef nd, Pawn ___pawn, ref bool __result)
        {
            if (!__result || nd == null || !HiddenNeedDefNames.Contains(nd.defName))
            {
                return;
            }

            LifeStageDef stage = ___pawn?.ageTracker?.CurLifeStage;
            if (stage != null && BabyLifeStageDefNames.Contains(stage.defName))
            {
                __result = false;
            }
        }
    }
}
