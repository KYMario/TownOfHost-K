using System;
using System.Collections.Generic;
using System.Linq;
using AmongUs.Data;
using AmongUs.GameOptions;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using InnerNet;
using TownOfHost.Modules;
using TownOfHost.Modules.ChatManager;
using TownOfHost.Roles;
using TownOfHost.Roles.Core;
using TownOfHost.Roles.Neutral;
using static TownOfHost.Translator;

namespace TownOfHost
{
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
    class OnGameJoinedPatch
    {
        public static bool IsSendWait;
        public static void Postfix(AmongUsClient __instance)
        {
            while (!Options.IsLoaded) System.Threading.Tasks.Task.Delay(1);

            IsSendWait = true;
            Logger.Info($"{__instance.GameId}に参加", "OnGameJoined");
            SelectRolesPatch.Disconnected.Clear();
            ChatControllerUpdatePatch.IsQuickChatOnly = false;
            GameStates.IsOutro = false;
            GameStates.Intro = false;
            Main.playerVersion = new Dictionary<byte, PlayerVersion>();
            RPC.RpcVersionCheck();
            SoundManager.Instance.ChangeAmbienceVolume(DataManager.Settings.Audio.AmbienceVolume);
            ChatUpdatePatch.DoBlockChat = false;
            GameStates.InGame = false;
            Main.ForcedGameEndColl = 0;
            GameStates.canmusic = true;
            MainMenuManagerPatch.DestroyButton();
            StreamerInfo.JoinGame();
            SlotRoleAssign.Reset();
            ErrorText.Instance.Clear();
            foreach (var pc in PlayerCatch.AllPlayerControls)
            {
                if (pc == null) continue;
                Logger.Info($"FriendCore:{pc.FriendCode},Puid:{pc.GetClient()?.ProductUserId}", "Session");

                OnPlayerJoinedPatch.checkjoin(pc.GetClient());
            }
            CustomSpawnManager.UpdateOptionName();
            if (AmongUsClient.Instance.AmHost) //以下、ホストのみ実行
            {
                _ = new LateTask(() =>
                {
                    CreatePlayerPatch.OnComebackMessage();
                    IsSendWait = false;
                }, 8, "LateGameLogSend", true);
                if (Main.NormalOptions.KillCooldown == 0f)
                    Main.NormalOptions.KillCooldown = Main.LastKillCooldown.Value;

                AURoleOptions.SetOpt(Main.NormalOptions.Cast<IGameOptions>());
                if (AURoleOptions.ShapeshifterCooldown == 0f)
                    AURoleOptions.ShapeshifterCooldown = Main.LastShapeshifterCooldown.Value;

                NormalGameOptionsV12 gameOptions = Main.NormalOptions.TryCast<NormalGameOptionsV12>();
                if (Main.NormalOptions.NumImpostors == 0 && GameStates.IsOnlineGame)
                    gameOptions.SetInt(Int32OptionNames.NumImpostors, 1);

                gameOptions.RoleOptions.SetRoleRate(RoleTypes.Scientist, 0, 0);
                gameOptions.RoleOptions.SetRoleRate(RoleTypes.Engineer, 0, 0);
                gameOptions.RoleOptions.SetRoleRate(RoleTypes.Tracker, 0, 0);
                gameOptions.RoleOptions.SetRoleRate(RoleTypes.Noisemaker, 0, 0);
                gameOptions.RoleOptions.SetRoleRate(RoleTypes.Shapeshifter, 0, 0);
                gameOptions.RoleOptions.SetRoleRate(RoleTypes.Phantom, 0, 0);
                gameOptions.RoleOptions.SetRoleRate(RoleTypes.Detective, 0, 0);
                gameOptions.RoleOptions.SetRoleRate(RoleTypes.Viper, 0, 0);
                gameOptions.RoleOptions.SetRoleRate(RoleTypes.Judge, 0, 0);//アプデ対応　　　　　　　　　　　　　　　↓これ忘れやすい
                Main.NormalOptions.roleOptions.TryGetRoleOptions(RoleTypes.GuardianAngel, out GuardianAngelRoleOptionsV12 roleData);
                gameOptions.RoleOptions.SetRoleRate(RoleTypes.SpiritGuide, 0, 0);
                gameOptions.SetBool(BoolOptionNames.ConfirmImpostor, false);
                gameOptions.SetInt(Int32OptionNames.TaskBarMode, 2);
                if (Main.NormalOptions.MaxPlayers > 15)
                {
                    Main.NormalOptions.SetInt(Int32OptionNames.MaxPlayers, 15);
                }
                roleData.ProtectionDurationSeconds = 9999999999;
                foreach (var option in OptionItem.AllOptions)
                {
                    if ((Event.OptionLoad.Contains(option.Name) && !Event.Special) &&
                    (Event.CheckRole(option.CustomRole) is false)) option.SetValue(0);
                }
                VanillaOptionHolder.SetVanillaValue();

                if (TaskBattle.IsAllMapMode)
                {
                    _ = new LateTask(() =>
                    {
                        if (GameStartManager.Instance.startState != GameStartManager.StartingStates.NotStarting)
                            return; //二重で開始しないように
                        GameStartManager.Instance.BeginGame();
                    }, 1f, "NextStart", true);
                }
            }
        }
    }
    [HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.DisconnectInternal))]
    class DisconnectInternalPatch
    {
        public static void Prefix(InnerNetClient __instance, DisconnectReasons reason, string stringReason)
        {
            StreamerInfo.DisconnectInternal();
            // 部屋変わる時のみ更新
            OnPlayerJoinedPatch.kickpuidlist = [];
            Logger.Info($"切断(理由:{reason}:{stringReason}, ping:{__instance.Ping},FriendCode:{__instance?.GetClient(__instance.ClientId)?.FriendCode},PUID:{__instance?.GetClient(__instance.ClientId)?.ProductUserId})", "Session");

            if (GameStates.IsFreePlay && CustomSpawnEditor.ActiveEditMode)
            {
                CustomSpawnManager.Save();
                CustomSpawnEditor.ActiveEditMode = false;
            }/*
            if (Utils.IsRestriction() && reason is DisconnectReasons.Hacking && !GameStates.InGame)
            {
                DataManager.Player.Customization.Visor = VisorData.EmptyId;
                DataManager.Player.Customization.Pet = PetData.EmptyId;
                DataManager.Player.Customization.Skin = SkinData.EmptyId;
                DataManager.Player.Customization.NamePlate = NamePlateData.EmptyId;
                DataManager.Player.Customization.colorID = 0;
                DataManager.Player.Customization.Hat = HatData.EmptyId;
                DataManager.Player.Customization.Name = "Dummy";
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte> option = new(AmongUs.Data.DataManager.Settings.Multiplayer.RawNormalHostOptions.Count);
            AmongUs.Data.DataManager.Settings.Multiplayer.RawNormalHostOptions = option;
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte> option2 = new(AmongUs.Data.DataManager.Settings.Multiplayer.RawHideNSeekSearchOptions.Count);
            AmongUs.Data.DataManager.Settings.Multiplayer.RawHideNSeekSearchOptions = option2;
                return;
            }*/

            if (AmongUsClient.Instance.AmHost && GameStates.InGame && reason is not DisconnectReasons.Destroy)
            {
                if (CustomSpawnEditor.ActiveEditMode) return;
                GameManager.Instance.RpcEndGame(GameOverReason.ImpostorDisconnect, false);
                LastGameSave.CreateIfNotExists(destroy: true);//落ちでも保存
            }
            Main.AssignSameRoles = false;
            //GameSettingMenuClosePatch.Postfix();
            CustomRoleManager.Dispose();
        }
    }
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerJoined))]
    class OnPlayerJoinedPatch
    {
        public static ICollection<string> kickpuidlist = [];
        public static void Postfix(AmongUsClient __instance, [HarmonyArgument(0)] ClientData client)
        {
            checkjoin(client);
            RPC.RpcVersionCheck();
        }
        public static void checkjoin(ClientData client)
        {
            if (AmongUsClient.Instance.AmHost is false) return;
            if (Options.BANKickjoinplayer.GetBool() && 4 < kickpuidlist.Count(id => id == client.ProductUserId))
            {
                Logger.seeingame(string.Format(GetString("Message.KickedByKickPlayer"), client.PlayerName));
                Logger.Info($"キック者の連続入室:{client?.PlayerName}をBANしました。", "Kick");
                AmongUsClient.Instance.KickPlayer(client.Id, true);
                return;
            }
            Logger.Info($"{client.PlayerName}(ClientID:{client.Id})(FriendCode:{client?.FriendCode ?? "???"})(PuId:{client?.ProductUserId ?? "???"})が参加", "Session");
            if (AmongUsClient.Instance.AmHost && client.FriendCode == "" && Options.KickPlayerFriendCodeNotExist.GetBool() && !GameStates.IsLocalGame && !Main.IsCs() && !BanManager.CheckWhiteList(client?.FriendCode, client?.ProductUserId))
            {
                AmongUsClient.Instance.KickPlayer(client.Id, false);
                kickpuidlist.Add(client.ProductUserId);
                Logger.seeingame(string.Format(GetString("Message.KickedByNoFriendCode"), client.PlayerName));
                Logger.Info($"フレンドコードがないプレイヤーを{client?.PlayerName}をキックしました。(NonFriendCode)", "Kick");
                return;
            }
            if (DestroyableSingleton<FriendsListManager>.Instance.IsPlayerBlockedUsername(client.FriendCode) && AmongUsClient.Instance.AmHost)
            {
                AmongUsClient.Instance.KickPlayer(client.Id, true);
                Logger.seeingame(string.Format(GetString("Message.KickedByBlocked"), client.PlayerName));
                Logger.seeingame($"{client?.PlayerName}({client.FriendCode})はブロック済みのため、BANしました");
                Logger.Info($"ブロック済みのプレイヤー{client?.PlayerName}({client.FriendCode})をBANしました。(block)", "BAN");
                return;
            }
            if (Options.KiclHotNotFriend.GetBool() && !GameStates.IsLocalGame && !Main.IsCs() && !(DestroyableSingleton<FriendsListManager>.Instance.IsPlayerFriend(client.ProductUserId) || client.FriendCode == PlayerControl.LocalPlayer.GetClient().FriendCode || Main.IsCs()) && AmongUsClient.Instance.AmHost && !BanManager.CheckWhiteList(client?.FriendCode, client?.ProductUserId))
            {
                AmongUsClient.Instance.KickPlayer(client.Id, false);
                kickpuidlist.Add(client.ProductUserId);
                Logger.seeingame(string.Format(GetString("Message.KickedByNoFriend"), $"{client?.PlayerName}({(client.FriendCode is "" ? "???" : client.FriendCode)})"));
                Logger.Info($"プレイヤー{client?.PlayerName}({client.FriendCode})をKickしました。(NotFriend)", "Kick");
                return;
            }
            if (Options.KickInitialName.GetBool() && !BanManager.CheckWhiteList(client?.FriendCode, client?.ProductUserId))
            {
                //一文字目が大文字 かつ 2文字目以降が小文字
                if (client.PlayerName.Substring(0, 1).ToString().RemoveDeltext("[A-Z]", "") == ""
                && client.PlayerName.Substring(1).ToString().RemoveDeltext("[a-z]", "") == "")
                {
                    List<string> wordlist = RandomNameGeneratorParsePatch.wordlist.OrderByDescending(x => x.Length).ToList();
                    var first = wordlist.FirstOrDefault(ward => client.PlayerName.ToLower().Contains(ward), null);
                    if (first is not null)
                    {
                        var name = client.PlayerName.ToLower().RemoveDeltext(first.ToString(), "");
                        var second = wordlist.FirstOrDefault(ward => name.Contains(ward), null);

                        if (second is not null)
                        {
                            if (name.RemoveDeltext(second) == "")
                            {
                                kickpuidlist.Add(client.ProductUserId);
                                AmongUsClient.Instance.KickPlayer(client.Id, false);
                                Logger.seeingame($"{client?.PlayerName}({client.FriendCode})は初期ネームと判断されたため、kickしました");
                                Logger.Info($"プレイヤー{client?.PlayerName}({client.FriendCode})をKickしました。(初期ネーム)", "Kick");
                            }
                        }
                    }
                }
            }
            BanManager.CheckBanPlayer(client);
            if (!BanManager.CheckWhiteList(client?.FriendCode, client?.ProductUserId))
            {
                BanManager.CheckDenyNamePlayer(client);
            }
            if (StreamerInfo.JoinPlayer(client) is false)
            {
                AmongUsClient.Instance.KickPlayer(client.Id, false);
                Logger.seeingame($"{client?.PlayerName}は参加希望者ではないため、kickしました");
                Logger.Info($"参加希望に無いプレイヤー{client?.PlayerName}({client.FriendCode})をKickしました。", "Kick");
                return;
            }
        }
    }
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerLeft))]
    class OnPlayerLeftPatch
    {
        public static bool IsIntroError;
        static void Prefix([HarmonyArgument(0)] ClientData data)
        {
            if (CustomRoles.Executioner.IsPresent())
                Executioner.ChangeRoleByTarget(data?.Character?.PlayerId ?? byte.MaxValue);
        }
        public static void Postfix(AmongUsClient __instance, [HarmonyArgument(0)] ClientData data, [HarmonyArgument(1)] DisconnectReasons reason)
        {
            var isFailure = false;
            if (GameStates.IsLobby) SuddenDeathMode.TeamReset();

            try
            {
                if (data == null)
                {
                    isFailure = true;
                    Logger.Warn("退出者のClientDataがnull", nameof(OnPlayerLeftPatch));
                }
                else if (data.Character == null)
                {
                    isFailure = true;
                    SetDisconnect(data);
                    Logger.Warn("退出者のPlayerControlがnull", nameof(OnPlayerLeftPatch));
                }
                else if (data.Character.Data == null)
                {
                    isFailure = true;
                    SetDisconnect(data);
                    Logger.Warn("退出者のPlayerInfoがnull", nameof(OnPlayerLeftPatch));
                }
                else
                {
                    if (GameStates.Intro || GameStates.IsInGame)
                    {
                        SelectRolesPatch.Disconnected.Add(data.Character.PlayerId);
                    }
                    if (GameStates.IsInGame)
                    {
                        //data.Character.Data.Role.Role = RoleTypes.CrewmateGhost;

                        Lovers.LoverDisconnected(data.Character);
                        var state = PlayerState.GetByPlayerId(data.Character.PlayerId);
                        if (state.DeathReason == CustomDeathReason.etc) //死因が設定されていなかったら
                        {
                            state.DeathReason = CustomDeathReason.Disconnected;
                            UtilsGameLog.AddGameLog("Disconnected", data.PlayerName + GetString("DeathReason.Disconnected"));
                        }
                        foreach (var role in CustomRoleManager.AllActiveRoles.Values)
                        {
                            role?.OnLeftPlayer(data.Character);
                        }
                        Twins.TwinsReset(data.Character.PlayerId);
                        state.SetDead();
                        AntiBlackout.OnDisconnect(data.Character.Data);
                        PlayerGameOptionsSender.RemoveSender(data.Character);
                        //PlayerCatch.AllPlayerControls.Do(pc => Camouflage.RpcSetSkin(pc, RevertToDefault: true, force: true));
                        UtilsNotifyRoles.NotifyRoles(NoCache: true);
                        ChatManager.OnDisconnectOrDeadPlayer(data.Character.PlayerId);
                    }
                    /*Croissant.diaries.Remove($"{data.Character.PlayerId}");
                    var diary = Croissant.diaries.Where(x => x.Value.day == data.Character.PlayerId).FirstOrDefault().Value;
                    if (diary != null) diary.day = byte.MaxValue;*/
                    Main.playerVersion.Remove(data.Character.PlayerId);
                    Logger.Info($"{data?.PlayerName ?? "('ω')"}(ClientID:{data.Id})が切断(理由:{reason}, ping:{AmongUsClient.Instance.Ping}), Platform:{data?.PlatformData?.Platform} , friendcode:{data?.FriendCode ?? "???"} , PuId:{data?.ProductUserId ?? "???"}", "Session");
                }
            }
            catch (Exception e)
            {
                Logger.Warn("切断処理中に例外が発生", nameof(OnPlayerLeftPatch));
                Logger.Exception(e, nameof(OnPlayerLeftPatch));
                isFailure = true;
            }

            if (isFailure)
            {
                Logger.Warn($"正常に完了しなかった切断 - 名前:{(data == null || data.PlayerName == null ? "(不明)" : data.PlayerName)}, 理由:{reason}, ping:{AmongUsClient.Instance.Ping}, Platform:{data?.PlatformData?.Platform ?? Platforms.Unknown} , friendcode:{data?.FriendCode ?? "???"} , PuId:{data?.ProductUserId ?? "???"}", "Session");
                ErrorText.Instance.AddError(AmongUsClient.Instance.GameState is InnerNetClient.GameStates.Started ? ErrorCode.OnPlayerLeftPostfixFailedInGame : ErrorCode.OnPlayerLeftPostfixFailedInLobby);
                IsIntroError = GameStates.Intro;
            }

            void SetDisconnect(ClientData data)
            {
                if (data == null) return;
                var info = GameData.Instance.AllPlayers.ToArray().Where(info => info.Puid == data.ProductUserId).FirstOrDefault();
                if (info == null) return;

                if (GameStates.Intro || GameStates.IsInGame)
                {
                    SelectRolesPatch.Disconnected.Add(info.PlayerId);
                }
                StreamerInfo.LeftPlayer(info);
            }
        }
    }

    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CreatePlayer))]
    class CreatePlayerPatch
    {
        public static void Postfix(AmongUsClient __instance, [HarmonyArgument(0)] ClientData client)
        {
            if (AmongUsClient.Instance.AmHost)
            {
                /*if (client?.Character?.PlayerId == 0)
                    _ = new LateTask(() => CheckPingPatch.Check = true, 10f, "Start Ping Check", true);*/
                //OptionItem.SyncAllOptions();

                _ = new LateTask(() =>
                {
                    if (client.Character == null) return;
                    TemplateManager.SendTemplate("welcome", client.Character.PlayerId, true);

                    if (OnPlayerLeftPatch.IsIntroError && client.Character.PlayerId == PlayerControl.LocalPlayer.PlayerId)
                    {
                        //Utils.SendMessage(GetString("IntroLeftPlayerError"), client.Character.PlayerId);
                        OnPlayerLeftPatch.IsIntroError = false;
                    }
                    Utils.ApplySuffix(client.Character, true);
                    if (OnGameJoinedPatch.IsSendWait) return;
                    OnComebackMessage(client.Character.PlayerId);

                }, 3.0f, "Welcome Meg");
            }
        }

        public static void OnComebackMessage(byte Sendto = byte.MaxValue)
        {
            if (Main.UseingJapanese)
            {
                var varsion = Main.PluginShowVersion;
                var text = $"<size=70%>この部屋では\n<{Main.ModColor}><size=180%><b>{Main.ModName}</color></b></size> v.{varsion}\nを導入しております。<size=40%>\n\n</size>現在AmongUsでは、<#fc8803>公開ルームでのMod利用はできません</color><size=80%>\n";
                var text2 = "</size><#ff1919>公開ルームからMod部屋へ勧誘/誘導をするのは<b>禁止</b>です</color>。<size=40%>\n<#ff1919>勧誘/誘導行為</color>にあった場合はスクリーンショット等と一緒に開発者にお知らせください。";
                var text3 = "\n\nコマンド一覧は「/cmd /h」と送信することで確認できます。";//"</size>\n<size=60%>\n☆参加型配信を行ったり、SNSで募集するのは?\n<size=50%>→<#352ac9>全然大丈夫です!!やっちゃってください!!</color>\n　<#fc8803>バニラAmongUsの公開ルーム</color>での<red>宣伝/勧誘/誘導</color>がダメなのです!!</size>";
                var text4 = "";//"\n☆開発者から許可貰ってるって言ってる?　　\n<size=50%>→<#c9145a>個々で許可を出しておりません</color>!!大噓つきですよ!!</size>\n☆公開ルームに参加し、コード宣伝して「来てね～」って言うのは?\n<size=50%>→<#ff1919>勧誘/誘導</color>に当たるのでダメです。迷惑考えてくださいよ!!";
                Utils.SendMessage($"{text}{text2}{text3}{text4}", Sendto, $"<{Main.ModColor}>【This Room Use \"Town Of Host-K\"】</color>");
            }
            else
            {
                var varsion = Main.PluginShowVersion;
                var text = $"<size=70%>This Room Use \n<{Main.ModColor}><size=180%><b>{Main.ModName}</color></b></size> v.{varsion}\n<size=40%>\n\n</size>Mods are currently not available in <#fc8803> public rooms in AmongUs.</color><size=80%>\n";
                var text2 = "</size><#ff1919>Solicitation or inducement from a public room to a mod room is <b>forbidden</b></color>. <size=40%>\nIf you encounter any <#ff1919>solicitation or inducement</color>, please notify the developer with a screenshot or other information.";
                Utils.SendMessage($"{text}{text2}", Sendto, $"<{Main.ModColor}>【This Room Use \"Town Of Host-K\"】</color>");
            }

            if (Options.AutoDisplayLastResult.GetBool() && PlayerState.AllPlayerStates.Count != 0 && (Sendto == byte.MaxValue || Main.clientIdList.Contains(Sendto.GetPlayerControl()?.GetClientId() ?? -1)))
            {
                if (!AmongUsClient.Instance.IsGameStarted && !Main.AssignSameRoles)
                {
                    UtilsGameLog.ShowLastResult(Sendto);
                }
            }
            if (Options.AutoDisplayKillLog.GetBool() && PlayerState.AllPlayerStates.Count != 0 && (Sendto == byte.MaxValue || Main.clientIdList.Contains(Sendto.GetPlayerControl()?.GetClientId() ?? -1)))
            {
                if (!GameStates.IsInGame)
                {
                    UtilsGameLog.ShowKillLog(Sendto);
                }
            }
            if (Main.DebugVersion)
            {
                if (Main.UseingJapanese)
                    Utils.SendMessage($"<size=120%>☆これはデバッグ版です☆</size>\n<line-height=80%><size=70%>\n・正式リリース版ではありません。\n・バグが発生する場合があります。\nバグが発生した場合はTOH-KのDiscordで報告すること!", Sendto, "<#ff1919>【=====　これはデバッグ版です　=====】</color>");
                else
                    Utils.SendMessage($"<size=120%>☆This is a debug version☆</size=120%>\n<line-height=80%><size=70%>This is not an official release version. \n If you encounter a bug, report it on TOH-K Discord!", Sendto, "<#ff1919>【==　This is Debug version　==】</color>");
            }
        }
    }

    [HarmonyPatch(typeof(RandomNameGenerator), nameof(RandomNameGenerator.Parse))]
    class RandomNameGeneratorParsePatch
    {
        public static ICollection<string> wordlist = [];
        public static void Postfix(RandomNameGenerator __instance)
        {
            foreach (var data in __instance.WordGroups.Values)
            {
                foreach (var text in data)
                {
                    var ward = text.Replace(" Of", "").Replace(" The", "").ToString();
                    wordlist.Add(text);
                }
            }
        }
    }
}
