using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CarniFix
{
    /// <summary>
    /// Alien_CarniMama が子供(HumanlikeChild)になった瞬間に、独自のhediffを1つ付与する。
    /// 直前のライフステージは問わない(赤ん坊から、またはToddlers modの幼児から、どちらでも動く)。
    ///   ・人工生育槽に入っている最中に子供になった → Mama_Thorn
    ///   ・それ以外(自然に育った)                  → Hediff_MamaGrowth
    /// どちらかを既に持っているポーンには何もしない。
    ///
    /// 使っているバニラの仕組み: LifeStageWorker.Notify_LifeStageStarted(Pawn, LifeStageDef)
    /// 「ポーンが新しいライフステージに入ったとき」に呼ばれるメソッド。
    /// ライフステージごとに実装するクラス(LifeStageWorker の派生)が違う可能性があるので、
    /// このメソッドを持つ全クラスにパッチを当てる。複数回呼ばれても、二重付与はしない。
    /// </summary>
    [HarmonyPatch]
    public static class Patch_LifeStageStarted_MamaGrowth
    {
        private const string RaceDefName = "Alien_CarniMama";
        private const string GrowthHediffDefName = "Hediff_MamaGrowth";
        private const string VatHediffDefName = "Mama_Thorn";
        private const string AttachPartDefName = "CarniMama_Tentacles";

        // 「子供」と見なすライフステージ。
        private static readonly HashSet<string> ChildStages = new HashSet<string> { "HumanlikeChild" };

        // Notify_LifeStageStarted を持つ全クラスのメソッドを対象にする
        public static IEnumerable<MethodBase> TargetMethods()
        {
            List<Type> types = GenTypes.AllSubclasses(typeof(LifeStageWorker)).ToList();
            types.Add(typeof(LifeStageWorker));
            foreach (Type type in types.Distinct())
            {
                MethodInfo method = AccessTools.DeclaredMethod(
                    type, "Notify_LifeStageStarted", new[] { typeof(Pawn), typeof(LifeStageDef) });
                if (method != null)
                {
                    yield return method;
                }
            }
        }

        // __0 = pawn, __1 = previousLifeStage (引数の位置で受け取る記法。元の引数名に依存しない)
        public static void Postfix(Pawn __0, LifeStageDef __1)
        {
            try
            {
                Apply(__0, __1);
            }
            catch (Exception ex)
            {
                Log.Error("[CarniFix] Mama のhediff付与で例外: " + ex);
            }
        }

        private static void Apply(Pawn pawn, LifeStageDef previousStage)
        {
            // 最初に種族で絞る。Mama以外のポーンはここで即終了する(ステージが変わる時にしか呼ばれないので負荷は小さい)
            if (pawn == null || previousStage == null || pawn.def == null || pawn.def.defName != RaceDefName)
            {
                return;
            }
            if (!ModsConfig.BiotechActive)
            {
                return;
            }

            // 「子供のステージに入った」瞬間だけ。直前が何のステージ(赤ん坊・幼児など)かは問わない。
            // 直前もすでに子供だった場合(同じステージの再開始など)は何もしない。
            LifeStageDef currentStage = pawn.ageTracker?.CurLifeStage;
            if (currentStage == null || !ChildStages.Contains(currentStage.defName) || ChildStages.Contains(previousStage.defName))
            {
                return;
            }

            HediffDef growthDef = DefDatabase<HediffDef>.GetNamedSilentFail(GrowthHediffDefName);
            HediffDef vatDef = DefDatabase<HediffDef>.GetNamedSilentFail(VatHediffDefName);
            if (growthDef == null || vatDef == null)
            {
                Log.Warning("[CarniFix] " + GrowthHediffDefName + " または " + VatHediffDefName + " が見つかりません。");
                return;
            }

            // どちらか持っていれば何もしない(複数回呼ばれても二重付与しない)
            if (pawn.health.hediffSet.HasHediff(growthDef) || pawn.health.hediffSet.HasHediff(vatDef))
            {
                return;
            }

            bool grewInVat = IsInGrowthVat(pawn);
            HediffDef chosen = grewInVat ? vatDef : growthDef;

            BodyPartRecord part = pawn.RaceProps.body.AllParts.FirstOrDefault(p => p.def.defName == AttachPartDefName);
            Hediff hediff = HediffMaker.MakeHediff(chosen, pawn, part);
            pawn.health.AddHediff(hediff, part);

            if (Prefs.DevMode)
            {
                Log.Message("[CarniFix] " + pawn.LabelShort + " に " + chosen.defName + " を付与しました。(人工生育槽: " + grewInVat + ")");
            }
        }

        // 子供になった瞬間に人工生育槽の中にいるか。
        // 槽の中ではバニラが生育を加速するので、ステージが変わる瞬間も槽の中にいる。
        private static bool IsInGrowthVat(Pawn pawn)
        {
            if (pawn.ParentHolder is Building_GrowthVat)
            {
                return true;
            }

            // 念のため、槽の中にいる間に付くバニラのhediffでも判定する(定義が無ければ無視される)
            HediffDef vatGrowing = DefDatabase<HediffDef>.GetNamedSilentFail("VatGrowing");
            return vatGrowing != null && pawn.health.hediffSet.HasHediff(vatGrowing);
        }
    }
}
