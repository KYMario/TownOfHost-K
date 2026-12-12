using AmongUs.GameOptions;
using Hazel;
using TownOfHost.Roles.Core;
using TownOfHost.Roles.Core.Interfaces;

namespace TownOfHost.Roles.Madmate;

public sealed class MadWare : RoleBase, IKillFlashSeeable, IDeathReasonSeeable
{
    public static readonly SimpleRoleInfo RoleInfo =
        SimpleRoleInfo.Create(
            typeof(MadWare),
            player => new MadWare(player),
            CustomRoles.MadWare,
            () => OptionCanVent.GetBool() ? RoleTypes.Engineer : RoleTypes.Crewmate,
            CustomRoleTypes.Madmate,
            25000,
            SetupOptionItem,
            "MWa",
            OptionSort: (4, 3)
        );
    public MadWare(PlayerControl player)
    : base(
        RoleInfo,
        player,
        () => HasTask.False
    )
    {
        canSeeKillFlash = Options.MadmateCanSeeKillFlash.GetBool();
        canSeeDeathReason = Options.MadmateCanSeeDeathReason.GetBool();
        ventCooldown = Options.MadmateVentCooldown.GetFloat();
        inventmaxtime = Options.MadmateVentMaxTime.GetFloat();

        AddReacotr = OptionReactorAddPoint.GetInt();
        AddLight = OptionLightSabotageAddPoint.GetInt();
        AddComms = OptionCommsAddPoint.GetInt();
        RemoveSabotageCooldownPoint = OptionRemoveSabotageCooldownPoint.GetInt();
        KnowImposotrPoint = OptionKnowImposotrPoint.GetInt();
        AddAddonPoint = OptionAddAddon.GetInt();
        RemoveSabotageCooldown = 0;
        IsKnowImposotr = false;
        CanUseAddon = false;
        ClearFixRecord();
    }
    static bool canSeeKillFlash, canSeeDeathReason;
    static float ventCooldown, inventmaxtime;
    static OptionItem OptionCanVent;

    static OptionItem OptionReactorAddPoint, OptionLightSabotageAddPoint, OptionCommsAddPoint;
    static int AddReacotr, AddLight, AddComms;

    static OptionItem OptionRemoveSabotageCooldown, OptionRemoveSabotageCooldownPoint; static int RemoveSabotageCooldownPoint;
    static OptionItem OptionKnowImposotrPoint; static int KnowImposotrPoint;
    static OptionItem OptionAddAddon; static int AddAddonPoint;
    bool IsKnowImposotr;
    public bool CanUseAddon;
    enum OptionName
    {
        MadWareReactorAddPoint, MadWareLightAddPoint, MadWareCommsAddPoint,
        MadWareKnowImpostorPoint, MadWareCanUseAddon,
        MadWareRemoveSabotageCooldown, MadWareRemoveSabotagePoint
    }

    byte MyfixAmout;
    SystemTypes FixSabotageType;
    int HavePoint;
    public static float RemoveSabotageCooldown;
    private static void SetupOptionItem()
    {
        OptionCanVent = BooleanOptionItem.Create(RoleInfo, 10, GeneralOption.CanVent, false, false);
        ObjectOptionitem.Create(RoleInfo, 11, "MadWare_AddPotint", true, null).SetOptionName(() => "Sabotage Point");
        OptionReactorAddPoint = IntegerOptionItem.Create(RoleInfo, 12, OptionName.MadWareReactorAddPoint, new(0, 30, 1), 0, false);
        OptionCommsAddPoint = IntegerOptionItem.Create(RoleInfo, 13, OptionName.MadWareCommsAddPoint, new(0, 30, 1), 1, false);
        OptionLightSabotageAddPoint = IntegerOptionItem.Create(RoleInfo, 14, OptionName.MadWareLightAddPoint, new(0, 30, 1), 1, false);
        ObjectOptionitem.Create(RoleInfo, 15, "MadWare_Buff", true, null).SetOptionName(() => "Buff Option");
        OptionKnowImposotrPoint = IntegerOptionItem.Create(RoleInfo, 16, OptionName.MadWareKnowImpostorPoint, new(0, 100, 1), 2, false).SetZeroNotation(OptionZeroNotation.Off);
        OptionRemoveSabotageCooldownPoint = IntegerOptionItem.Create(RoleInfo, 17, OptionName.MadWareRemoveSabotagePoint, new(0, 100, 1), 5, false).SetZeroNotation(OptionZeroNotation.Off);
        OptionRemoveSabotageCooldown = FloatOptionItem.Create(RoleInfo, 18, OptionName.MadWareRemoveSabotageCooldown, new(0.5f, 25f, 0.1f), 3, false, OptionRemoveSabotageCooldownPoint).SetValueFormat(OptionFormat.Seconds);
        OptionAddAddon = IntegerOptionItem.Create(RoleInfo, 19, OptionName.MadWareCanUseAddon, new(0, 100, 1), 3, false).SetZeroNotation(OptionZeroNotation.Off);
        RoleAddAddons.Create(RoleInfo, 30, MadMate: true, DefaaultOn: true);
    }
    public override void ApplyGameOptions(IGameOptions opt)
    {
        AURoleOptions.EngineerCooldown = ventCooldown;
        AURoleOptions.EngineerInVentMaxTime = inventmaxtime;
    }
    public bool? CheckKillFlash(MurderInfo info) => canSeeKillFlash;
    public bool? CheckSeeDeathReason(PlayerControl seen) => canSeeDeathReason;
    public override CustomRoles TellResults(PlayerControl player) => Options.MadTellOpt();

    public override void Add()
    {
        RemoveSabotageCooldown = 0;
        ClearFixRecord();
    }
    public override void OnDestroy() => RemoveSabotageCooldown = 0;
    public override void OnStartMeeting() => ClearFixRecord();
    public override void OnFixSabotage(PlayerControl player, SystemTypes systemTypes, byte amount)
    {
        // 完了後に残った修復パケットは、次のサボタージュの参加扱いにしない
        if (!Main.IsActiveSabotage) return;
        if (Main.SabotageType != systemTypes) return;
        if (GameStates.CalledMeeting) return;
        if (amount is 32 or 33) return;

        if (player.PlayerId == Player.PlayerId)
        {
            MyfixAmout = amount;
            FixSabotageType = systemTypes;
            Logger.Info($"{player.PlayerId},Fix: {MyfixAmout}", "MadWare");
        }/* 別の人が修復した判定が来たら消すのも考えたが2人同時で修復などで検知できなさそう。
        else if (MyfixAmout == amount)
        {
            MyfixAmout = byte.MaxValue;
            Logger.Info($"{player.PlayerId},Reset: {MyfixAmout}", "MadWare");
        }*/
    }

    public override void AfterSabotage(SystemTypes systemType)
    {
        if (AmongUsClient.Instance.AmHost is false) return;
        // 今回のサボタージュを本人が修復している & 会議による解除でない
        if (MyfixAmout is not byte.MaxValue && FixSabotageType == systemType && !GameStates.CalledMeeting)
        {
            var oldpoint = HavePoint;
            switch (systemType)
            {
                case SystemTypes.Reactor:
                case SystemTypes.LifeSupp:
                case SystemTypes.Laboratory:
                case SystemTypes.HeliSabotage:
                    HavePoint += AddReacotr;
                    break;
                case SystemTypes.Electrical:
                    HavePoint += AddLight;
                    break;
                case SystemTypes.Comms:
                    HavePoint += AddComms;
                    break;
            }
            if (oldpoint != HavePoint)
            {
                CheckAbilityRelese(oldpoint);
                Player.RpcProtectedMurderPlayer();
                UtilsGameLog.AddGameLog("MadWare", string.Format(GetString("MadWareGameLog"), HavePoint - oldpoint, HavePoint));
                SendRpc();
            }
        }
        ClearFixRecord();
    }

    void ClearFixRecord()
    {
        MyfixAmout = byte.MaxValue;
        FixSabotageType = SystemTypes.Hallway;
    }

    void CheckAbilityRelese(int oldpoint)
    {
        Logger.Info($"{Player.PlayerId}-{oldpoint}:{HavePoint}", "MadWare");
        bool IsSendNotifyRole = false;
        // Offではない 旧ポイントでは付与されていない 新ポイントでは超した
        if (AddAddonPoint is not 0 && oldpoint < AddAddonPoint && AddAddonPoint <= HavePoint)
        {
            IsSendNotifyRole = true;
            CanUseAddon = true;
            Logger.Info($"{Player.PlayerId}:AddAddon", "MadWare");
        }
        if (RemoveSabotageCooldownPoint is not 0 && oldpoint < RemoveSabotageCooldownPoint && RemoveSabotageCooldownPoint <= HavePoint)
        {
            IsSendNotifyRole = true;
            RemoveSabotageCooldown -= OptionRemoveSabotageCooldown.GetFloat();
            Logger.Info($"{Player.PlayerId}:SabotageCooldown{RemoveSabotageCooldown}", "MadWare");
        }
        if (KnowImposotrPoint is not 0 && oldpoint < KnowImposotrPoint && KnowImposotrPoint <= HavePoint)
        {
            IsSendNotifyRole = true;
            IsKnowImposotr = true;
            Logger.Info($"{Player.PlayerId}:KnowImpostor", "MadWare");
        }
        if (IsSendNotifyRole)
            _ = new LateTask(() => UtilsNotifyRoles.NotifyRoles(SpecifySeer: Player), 1f, "NeuMadNotifyRole", true);
    }

    public override string GetMark(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false)
    {
        seen ??= seer;
        if (IsKnowImposotr)
        {
            var role = seen.GetCustomRole();
            if (role.IsImpostor() || role is CustomRoles.WolfBoy or CustomRoles.Egoist)
                return "<#ff1919>★</color>";
        }
        return "";
    }
    public override string GetProgressText(bool comms = false, bool GameLog = false)
    {
        var text = $" ({HavePoint})";
        var addtext = "";

        if (IsKnowImposotr) addtext += "★";
        if (RemoveSabotageCooldown != 0) addtext += "⊖";
        return Utils.ColorString(ModColors.MadMateOrenge, text + $"{addtext}");
    }

    void SendRpc()
    {
        if (AmongUsClient.Instance.AmHost is false) return;
        using var sender = CreateSender();
        sender.Writer.Write(HavePoint);
    }

    public override void ReceiveRPC(MessageReader reader)
    {
        var oldpoint = HavePoint;
        HavePoint = reader.ReadInt32();
        CheckAbilityRelese(oldpoint);
    }
}
