using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using AmongUs.GameOptions;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using HarmonyLib;
using UnityEngine;

using TownOfHost.Modules;
using TownOfHost.Roles.Core;
using TownOfHost.Roles.Core.Interfaces;
using TownOfHost.Roles.Neutral;
using TownOfHost.Roles.AddOns.Neutral;
using TownOfHost.Roles.AddOns.Common;
using TownOfHost.Roles.Crewmate;
using TownOfHost.Roles.Ghost;
using TownOfHost.Patches;

namespace TownOfHost
{
    [HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.CheckEndCriteria))]
    class GameEndChecker
    {
        private static GameEndPredicate predicate;
        static float afterMeetingDeathWaitStart = -1f;
        const float AfterMeetingDeathTimeout = 8f;
        public static bool Prefix()
        {
            if (!AmongUsClient.Instance.AmHost) return true;

            if (predicate == null)
            {
                if (CustomWinnerHolder.WinnerTeam != CustomWinner.Default) return false;
                Logger.Warn("ゲーム終了判定が未初期化のため、現在のゲームモードに合わせて初期化します", "GameEndChecker");
                EnsurePredicate();
                if (predicate == null) return false;
            }

            //ゲーム終了しないモードで廃村以外の場合は中断
            if (Main.DontGameSet && CustomWinnerHolder.WinnerTeam != CustomWinner.Draw) return false;

            //カススポエディターでは終了させたくないので中断
            if (CustomSpawnEditor.ActiveEditMode) return false;

            //後追いが残っていても、一定時間で打ち切って勝敗判定へ進む
            if (predicate is NormalGameEndPredicate && 0 < Main.AfterMeetingDeathPlayers.Count)
            {
                if (afterMeetingDeathWaitStart < 0f) afterMeetingDeathWaitStart = Time.unscaledTime;
                bool ready = 3 < GameStates.turntimer && GameStates.task;
                bool timedOut = Time.unscaledTime - afterMeetingDeathWaitStart > AfterMeetingDeathTimeout;
                if (!ready && !timedOut) return false;
                ApplyAfterMeetingDeaths();
                afterMeetingDeathWaitStart = -1f;
            }
            else afterMeetingDeathWaitStart = -1f;
            //廃村用に初期値を設定
            var reason = GameOverReason.ImpostorsByKill;

            //ゲーム終了判定
            predicate.CheckForEndGame(out reason);

            //ゲーム終了時
            if (CustomWinnerHolder.WinnerTeam is not CustomWinner.Default)
            {
                //カモフラージュ強制解除
                PlayerCatch.AllPlayerControls.Do(pc => Camouflage.RpcSetSkin(pc, ForceRevert: true, RevertToDefault: true));

                if (Options.CurrentGameMode != CustomGameMode.Standard || !SuddenDeathMode.NowSuddenDeathMode)
                    switch (CustomWinnerHolder.WinnerTeam)
                    {
                        case CustomWinner.Crewmate:
                            PlayerCatch.AllPlayerControls
                                .Where(pc => pc.Is(CustomRoleTypes.Crewmate) && !pc.GetCustomRole().IsLovers()
                                && !pc.Is(CustomRoles.Amanojaku) && !pc.Is(CustomRoles.Jackaldoll) && !pc.Is(CustomRoles.SKMadmate)
                                && ((pc.Is(CustomRoles.Staff) && (pc.GetRoleClass() as Staff).EndedTaskInAlive) || !pc.Is(CustomRoles.Staff)))
                                .Do(pc => CustomWinnerHolder.WinnerIds.Add(pc.PlayerId));
                            //if (Monochromer.CheckWin(reason)) break;
                            foreach (var pc in PlayerCatch.AllPlayerControls)
                            {
                                if (pc.GetCustomRole() is CustomRoles.SKMadmate or CustomRoles.Jackaldoll ||
                                    pc.IsLovers())
                                    CustomWinnerHolder.CantWinPlayerIds.Add(pc.PlayerId);
                            }
                            break;
                        case CustomWinner.Impostor:

                            PlayerCatch.AllPlayerControls
                                .Where(pc => (pc.Is(CustomRoleTypes.Impostor) || pc.Is(CustomRoleTypes.Madmate) || pc.Is(CustomRoles.SKMadmate)) && (!pc.GetCustomRole().IsLovers() || !pc.Is(CustomRoles.Jackaldoll)))
                                .Do(pc => CustomWinnerHolder.WinnerIds.Add(pc.PlayerId));
                            if (Egoist.CheckWin()) break;
                            foreach (var pc in PlayerCatch.AllPlayerControls)
                            {
                                if (pc.GetCustomRole() is CustomRoles.Jackaldoll ||
                                    pc.IsLovers())
                                    CustomWinnerHolder.CantWinPlayerIds.Add(pc.PlayerId);
                            }
                            break;
                        default:
                            //ラバー勝利以外の時にラバーをしめt...勝利を剥奪する処理。
                            //どーせ追加なら追加勝利するやろし乗っ取りなら乗っ取りやし。
                            if (CustomWinnerHolder.WinnerTeam.IsLovers())
                                break;
                            PlayerCatch.AllPlayerControls
                                .Where(p => p.IsLovers())
                                .Do(p => CustomWinnerHolder.CantWinPlayerIds.Add(p.PlayerId));
                            break;
                    }
                //チーム戦で勝者がチームじゃない時(単独勝利とかね)
                if (SuddenDeathMode.NowSuddenDeathTemeMode && !(CustomWinnerHolder.WinnerTeam is CustomWinner.SuddenDeathRed or CustomWinner.SuddenDeathBlue or CustomWinner.SuddenDeathGreen or CustomWinner.SuddenDeathYellow or CustomWinner.PurpleLovers))
                {
                    SuddenDeathMode.TeamAllWin();
                }
                if (CustomWinnerHolder.WinnerTeam is not CustomWinner.Draw and not CustomWinner.None)
                {
                    if (!reason.Equals(GameOverReason.CrewmatesByTask))
                    {
                        Lovers.LoversSoloWin(ref reason);
                    }
                    if (reason.Equals(GameOverReason.CrewmatesByTask))//タスクの場合リア充敗北☆
                    {
                        PlayerCatch.AllPlayerControls
                            .Where(pc => pc.IsLovers())
                            .Do(lover => CustomWinnerHolder.CantWinPlayerIds.Add(lover.PlayerId));
                    }
                    Lovers.LoversAddWin();

                    //追加勝利陣営
                    foreach (var pc in PlayerCatch.AllPlayerControls.Where(pc => !CustomWinnerHolder.WinnerIds.Contains(pc.PlayerId) || pc.GetCustomRole() is CustomRoles.Turncoat or CustomRoles.AllArounder))
                    {
                        if (!pc.IsLovers() && !pc.Is(CustomRoles.Amanojaku))
                        {
                            if (pc.GetRoleClass() is IAdditionalWinner additionalWinner)
                            {
                                var winnerRole = pc.GetCustomRole();
                                if (additionalWinner.CheckWin(ref winnerRole))
                                {
                                    Logger.Info($"{pc.Data.GetLogPlayerName()}:{winnerRole}での追加勝利", "AdditinalWinner");
                                    CustomWinnerHolder.WinnerIds.Add(pc.PlayerId);
                                    CustomWinnerHolder.AdditionalWinnerRoles.Add(winnerRole);
                                    continue;
                                }
                            }
                        }
                        LastNeutral.CheckAddWin(pc, reason);
                        Amanojaku.CheckWin(pc, reason);
                    }
                }
                if (CustomWinnerHolder.WinnerTeam is not CustomWinner.Draw)
                {
                    CurseMaker.CheckWin();
                    Fox.SFoxCheckWin(ref reason);
                }
                AsistingAngel.CheckAddWin();
                foreach (var phantomthiefplayer in PlayerCatch.AllAlivePlayerControls.Where(pc => pc.GetCustomRole() is CustomRoles.PhantomThief))
                {
                    if (phantomthiefplayer.GetRoleClass() is PhantomThief phantomThief)
                    {
                        phantomThief.CheckWin();
                    }
                }
                foreach (var player in PlayerCatch.AllPlayerControls)
                {
                    var roleclass = player.GetRoleClass();
                    roleclass?.CheckWinner(reason);
                }
                Twins.CheckAddWin();
                Faction.CheckWin();

                ShipStatus.Instance.enabled = false;
                if (CustomWinnerHolder.WinnerTeam != CustomWinner.Crewmate && (reason.Equals(GameOverReason.CrewmatesByTask) || reason.Equals(GameOverReason.CrewmatesByVote)))
                    reason = GameOverReason.ImpostorsByKill;

                Logger.Info($"{CustomWinnerHolder.WinnerTeam} ({reason})", "Winner");
                CustomWinnerHolder.winners.Do(winner => Logger.Info($"winnerteam:{winner} ({reason})", "Winner"));

                if (Options.OutroCrewWinreasonchenge.GetBool() && (reason.Equals(GameOverReason.CrewmatesByTask) || reason.Equals(GameOverReason.CrewmatesByVote)))
                    reason = GameOverReason.ImpostorsByVote;

                StartEndGame(reason);
                predicate = null;
            }
            return false;
        }
        public static void StartEndGame(GameOverReason reason)
        {
            AmongUsClient.Instance.StartCoroutine(CoEndGame(AmongUsClient.Instance, reason).WrapToIl2Cpp());
        }
        private static IEnumerator CoEndGame(AmongUsClient self, GameOverReason reason)
        {
            GameStates.IsOutro = true;
            // サーバー側のパケットサイズ制限によりCustomRpcSenderが利用できないため，遅延を挟むことで順番の整合性を保つ．

            // バニラ画面でのアウトロを正しくするためのゴーストロール化
            List<byte> ReviveRequiredPlayerIds = new();
            var winner = CustomWinnerHolder.WinnerTeam;
            foreach (var pc in PlayerCatch.AllPlayerControls)
            {
                if (winner == CustomWinner.Draw)
                {
                    SetGhostRole(ToGhostImpostor: true);
                    continue;
                }
                bool canWin = CustomWinnerHolder.WinnerIds.Contains(pc.PlayerId) ||
                        CustomWinnerHolder.WinnerRoles.Contains(pc.GetCustomRole());
                canWin &= !CustomWinnerHolder.CantWinPlayerIds.Contains(pc.PlayerId);
                bool isCrewmateWin = reason.Equals(GameOverReason.CrewmatesByVote) || reason.Equals(GameOverReason.CrewmatesByTask);
                SetGhostRole(ToGhostImpostor: canWin ^ isCrewmateWin);

                void SetGhostRole(bool ToGhostImpostor)
                {
                    var isDead = pc.Data.IsDead;
                    if (!isDead) ReviveRequiredPlayerIds.Add(pc.PlayerId);
                    if (ToGhostImpostor)
                    {
                        Logger.Info($"{pc.GetNameWithRole().RemoveHtmlTags()}: ImpostorGhostに変更", "ResetRoleAndEndGame");
                        pc.RpcSetRole(RoleTypes.ImpostorGhost, false);
                    }
                    else
                    {
                        Logger.Info($"{pc.GetNameWithRole().RemoveHtmlTags()}: CrewmateGhostに変更", "ResetRoleAndEndGame");
                        pc.RpcSetRole(RoleTypes.CrewmateGhost, false);
                    }
                    // 蘇生までの遅延の間にオートミュートをかけられないように元に戻しておく
                    pc.Data.IsDead = isDead;
                }
            }

            // CustomWinnerHolderの情報の同期
            if (PlayerCatch.AnyModClient())
            {
                var winnerWriter = self.StartRpcImmediately(PlayerControl.LocalPlayer.NetId, (byte)CustomRPC.EndGame, Hazel.SendOption.Reliable);
                CustomWinnerHolder.WriteTo(winnerWriter);
                self.FinishRpcImmediately(winnerWriter);
            }

            // 蘇生を確実にゴーストロール設定の後に届けるための遅延
            yield return WaitEndGameDelay;

            if (ReviveRequiredPlayerIds.Count > 0)
            {
                // 蘇生 パケットが膨れ上がって死ぬのを防ぐため，1送信につき1人ずつ蘇生する
                for (int i = 0; i < ReviveRequiredPlayerIds.Count; i++)
                {
                    var playerId = ReviveRequiredPlayerIds[i];
                    var playerInfo = GameData.Instance.GetPlayerById(playerId);
                    // 蘇生
                    playerInfo.IsDead = false;
                }
                GameDataSerializePatch.SerializeMessageCount++;
                RPC.RpcSyncAllNetworkedPlayer();
                GameDataSerializePatch.SerializeMessageCount--;
                // ゲーム終了を確実に最後に届けるための遅延
                yield return WaitEndGameDelay;
            }
            yield return WaitEndGameDelay;
            //ちゃんとバニラに試合結果表示させるための遅延
            try
            {
                SetRoleSummaryText();
            }
            catch (Exception ex)
            {
                Logger.Exception(ex, "SetRoleSummaryText");
                Logger.seeingame("非クライアントへのアウトロテキスト生成中にエラーが発生しました。");
            }
            yield return WaitEndGameDelay;

            // ゲーム終了
            GameManager.Instance.RpcEndGame(reason, false);
            CheckGetNomalAchievement.CallEndGame(reason);
        }
        private static void SetRoleSummaryText(CustomRpcSender sender = null)
        {
            var winners = new List<PlayerControl>(); //先に処理
            foreach (var pc in PlayerCatch.AllPlayerControls)
            {
                if (CustomWinnerHolder.WinnerIds.Contains(pc.PlayerId)) winners.Add(pc);
            }
            foreach (var team in CustomWinnerHolder.WinnerRoles)
            {
                winners.AddRange(PlayerCatch.AllPlayerControls.Where(p => p.Is(team) && !winners.Contains(p)));
            }
            foreach (var id in CustomWinnerHolder.CantWinPlayerIds)
            {
                var pc = PlayerCatch.GetPlayerById(id);
                if (pc == null) continue;
                winners.Remove(pc);
            }

            List<byte> winnerList = new();
            if (winners.Count != 0)
                foreach (var pc in winners)
                {
                    if (CustomWinnerHolder.WinnerTeam is not CustomWinner.Draw && pc.Is(CustomRoles.GM)) continue;
                    if (CustomWinnerHolder.WinnerIds.Contains(pc.PlayerId) && winnerList.Contains(pc.PlayerId)) continue;
                    if (CustomWinnerHolder.CantWinPlayerIds.Contains(pc.PlayerId)) continue;

                    winnerList.Add(pc.PlayerId);
                }
            var (CustomWinnerText, CustomWinnerColor, _, _, _) = UtilsGameLog.GetWinnerText(winnerList: winnerList);
            var winnerSize = GetScale(CustomWinnerText.RemoveHtmlTags().Length, 2, 3.3);
            // フォントサイズを制限
            CustomWinnerText = $"<size={winnerSize}>{CustomWinnerText}</size>";
            static double GetScale(int input, double min, double max)
                => min + (max - min) * (1 - (double)(input - 1) / 13);

            foreach (var pc in PlayerCatch.AllPlayerControls)
            {
                if (pc.PlayerId == PlayerControl.LocalPlayer.PlayerId) continue;
                if (pc == null) continue;
                var target = (winnerList.Contains(pc.PlayerId) ? pc : (winnerList.Count == 0 ? pc : PlayerCatch.GetPlayerById(winnerList.OrderBy(pc => pc).FirstOrDefault()) ?? pc)) ?? pc;
                var targetname = Main.AllPlayerNames[target.PlayerId];
                var text = $"<voffset=25>{CustomWinnerText}\n<voffset=0>{targetname}\n\n<voffset=24><size=40%><{Main.ModColor}>TownOfHost-K</color><#ffffff>v.{Main.PluginShowVersion}</size>";// sb.ToString() +$"\n</align><voffset=23>{CustomWinnerText}\n<voffset=45><size=1.75>{targetname}";
                if (text.Length > 320)
                {
                    Logger.Warn($"Gamelog:{text}", "SetRoleSummary");
                    text = text.RemoveDeltext("</color>");
                    if (text.Length > 320)
                    {
                        text = text.RemoveColorTags();
                    }
                }

                if (sender == null)
                {
                    target.RpcSetNamePrivate(text, true, pc, true);
                }
                else
                {
                    sender.AutoStartRpc(pc.NetId, (byte)RpcCalls.SetName, pc.GetClientId())
                        .Write(pc.Data.NetId)
                        .Write(text)
                        .Write(true)
                        .EndRpc();
                }
            }
        }
        private static WaitForSeconds WaitEndGameDelay => new(EndGameDelay);
        private const float EndGameDelay = 0.2f;

        public static void ApplyAfterMeetingDeaths()
        {
            foreach (var x in Main.AfterMeetingDeathPlayers.ToArray())
            {
                try
                {
                    var player = PlayerCatch.GetPlayerById(x.Key);
                    var state = PlayerState.GetByPlayerId(x.Key);
                    if (player == null || state == null)
                    {
                        Logger.Warn($"会議後死亡の対象がいない id={x.Key}", "GameEndDeath");
                        continue;
                    }
                    var roleClass = CustomRoleManager.GetByPlayerId(x.Key);
                    var requireResetCam = player.GetCustomRole().GetRoleInfo()?.IsDesyncImpostor == true;
                    Logger.Info($"{player.GetNameWithRole().RemoveHtmlTags()}を{x.Value}で死亡させました", "GameEndChecker");
                    state.DeathReason = x.Value;
                    player.RpcExileV3();
                    state.SetDead();
                    if (x.Value == CustomDeathReason.Suicide)
                        player.SetRealKiller(player, true);
                    if (requireResetCam)
                        player.ResetPlayerCam(1f);
                    if (roleClass is Executioner executioner && executioner.TargetId == x.Key)
                        Executioner.ChangeRoleByTarget(x.Key);
                }
                catch (Exception ex)
                {
                    Logger.Error($"{ex}", "GameEndDeath");
                }
            }
            Main.AfterMeetingDeathPlayers.Clear();
        }
        private static void EnsurePredicate()
        {
            switch (Options.CurrentGameMode)
            {
                case CustomGameMode.SuddenDeath:
                    SetPredicateToSadness();
                    break;
                case CustomGameMode.MurderMystery:
                    SetPredicateToMurderMystery();
                    break;
                case CustomGameMode.HideAndSeek:
                    SetPredicateToHideAndSeek();
                    break;
                case CustomGameMode.TaskBattle:
                    SetPredicateToTaskBattle();
                    break;
                default:
                    SetPredicateToNormal();
                    break;
            }
        }

        public static void SetPredicateToNormal() => predicate = new NormalGameEndPredicate();
        public static void SetPredicateToHideAndSeek() => predicate = new HideAndSeekGameEndPredicate();
        public static void SetPredicateToTaskBattle() => predicate = new TaskBattle.TaskBattleGameEndPredicate();
        public static void SetPredicateToMurderMystery() => predicate = new MurderMystery.MurderMysteryGameEndPredicate();
        public static void SetPredicateToSadness() => predicate = new SadnessGameEndPredicate();
    }
}