using System.Collections.Generic;
using Hazel;
using TownOfHost.Attributes;
using TownOfHost.Roles.Core;

namespace TownOfHost;

class Achievements
{
    public static List<Achievement> GameCompleteAchievement = new();
    public static List<(Achievement achievement, int addcount)> UpdateStatesAchievement = new();
    [GameModuleInitializer]
    public static void init()
    {
        UpdateStatesAchievement.Clear();
        GameCompleteAchievement.Clear();
        AllPlayerAchievements = new();
    }
    public static Dictionary<string, List<Achievement>> AllPlayerAchievements = new();
    public static void RpcCompleteAchievement(byte playerid, int flug, int id)
    {
        var achievement = Achievement.AllAchievements.TryGetValue(id, out var ac) ? ac : null;
        if (achievement is not null)
            RpcCompleteAchievement(playerid, flug, achievement);
    }
    public static void RpcCompleteAchievement(byte playerid, int flug, Achievement achievement, int addstate = 1)
    {
        try
        {
            if (flug == 0)
            {
                var key = playerid.GetPlayerControl().GetClient()?.ProductUserId ?? $"{PlayerCatch.GetPlayerInfoById(playerid).GetLogPlayerName()}";
                if (AllPlayerAchievements.TryGetValue(key, out var list))
                {
                    if (list.Contains(achievement) is false)
                    {
                        list.Add(achievement);
                        AllPlayerAchievements[key] = list;
                    }
                    else return;//もう送信済みなら以下の処理を行わない
                }
                else
                {
                    List<Achievement> achilist = [achievement];
                    AllPlayerAchievements.TryAdd(key, achilist);
                }
            }
            if (playerid == PlayerControl.LocalPlayer.PlayerId)
            {
                switch (flug)
                {
                    case 0:
                        GameCompleteAchievement.Add(achievement);
                        break;
                    case 1:
                        UpdateStatesAchievement.Add((achievement, addstate));
                        break;
                    case 2:
                        if (achievement.IsCompleted) return;
                        GameCompleteAchievement.Add(achievement);
                        break;
                }
                return;
            }
            else if (playerid.GetPlayerControl().IsModClient() && AmongUsClient.Instance.AmHost)
            {
                MessageWriter writer = AmongUsClient.Instance.StartRpcImmediately(PlayerControl.LocalPlayer.NetId, (byte)CustomRPC.GetAchievement, SendOption.None, -1);
                writer.Write(playerid);
                writer.Write(flug);
                writer.Write(achievement.id);
                AmongUsClient.Instance.FinishRpcImmediately(writer);
            }
        }
        catch { }
    }

    public static string ShowCompleteAchievement()
    {
        var text = "";
        foreach (var ach in GameCompleteAchievement)
        {
            text += GetAchievementNames(ach, "Title");
        }
        return text;
    }

    public static string GetAchievementNames(Achievement achievement, string key, int changetextflug = 0)
    {
        var name = $"{achievement.id}_{key}";
        if (Translator.achievementMaps.TryGetValue(name, out var n))
        {
            var text = n[Main.UsingJapanese ? 11 : 0];
            switch (changetextflug)
            {
                case 1: text = text.RemoveDeltext("<[^>]*?>", "???"); break;
                case 2: text = text.RemoveDeltext("<").RemoveDeltext(">"); break;
            }
            if (key == "Constraint" && text.StartsWith("-") && 0 < changetextflug) text = $"<i>{text}</i>";
            return text;
        }
        return "";
    }
    public static void UpdateAchievement()
    {
        if (Statistics.CheckAdd(false) is not "") return;
        foreach (var upac in UpdateStatesAchievement)
        {
            upac.achievement.Updatestates(upac.addcount);
            if (upac.achievement.step <= upac.achievement.states && upac.achievement.IsCompleted is false)
                GameCompleteAchievement.Add(upac.achievement);
        }
        foreach (var ac in GameCompleteAchievement)
        {
            ac.IsCompleted = true;
        }
        AchievementSaver.Save();
    }
    public static string GetAllAchievement()
    {
        var issave = Statistics.CheckAdd(false);
        if (issave is not "") return issave;
        var text = "★Achievement\n";
        foreach (var achi in GameCompleteAchievement)
        {
            var mark = "";
            var color = "";
            switch (achi.Difficulty)
            {
                case 0: mark += "◎"; color = "<#674020>"; break;
                case 1: mark += "◆"; color = "<#aacbf7>"; break;
                case 2: mark += "★"; color = "<#ffea4e>"; break;
                case 3: mark += "ф"; color = "<#17f7aa>"; break;
            }
            text += $"{color}{mark}" + "  ";
            text += $"～{GetAchievementNames(achi, "Title")}～</color>" + (achi.role is CustomRoles.NotAssigned ? "" : $"<size=60%>({UtilsRoleText.GetRoleColorAndtext(achi.role)})</size>");
            text += $"<size=60%>{GetAchievementNames(achi, "Info")}</size>";
            text += "\n";
        }
        return text;
    }
}

public class Achievement
{
    public static Dictionary<int, Achievement> AllAchievements = new();
    public CustomRoles role;
    public int id;
    public int step;
    public int states;
    public int Difficulty;
    public bool IsHidden;
    public bool IsCompleted;

    public Achievement(SimpleRoleInfo roleinfo, int id, int step, int states, int difficulty, bool IsHidden = false)
    {
        this.role = roleinfo.RoleName;
        this.id = roleinfo.ConfigId + id;
        this.step = step;
        this.states = states;
        this.IsHidden = IsHidden;
        Difficulty = difficulty;
        IsCompleted = false;
        if (!AllAchievements.TryAdd(this.id, this))
        {
            Logger.Error($"{this.id}({role}-{id})が重複してます", "Achievement");
        }
    }
    public Achievement(CustomRoles role, int id, int step, int states, int difficulty, bool IsHidden = false)
    {
        this.role = role;
        this.id = id;
        this.step = step;
        this.states = states;
        this.IsHidden = IsHidden;
        Difficulty = difficulty;
        IsCompleted = false;
        if (!AllAchievements.TryAdd(this.id, this))
        {
            Logger.Error($"{this.id}({role}-{id})が重複してます", "Achievement");
        }
    }
    public Achievement(NormalAchievementType type, int id, int step, int states, int difficulty, bool IsHidden = false)
    {
        this.role = CustomRoles.NotAssigned;
        this.id = ((int)type + 1) * 100000 + id;
        this.step = step;
        this.states = states;
        this.IsHidden = IsHidden;
        Difficulty = difficulty;
        IsCompleted = false;
        if (!AllAchievements.TryAdd(this.id, this))
        {
            Logger.Error($"{this.id}({role}-{id})が重複してます", "Achievement");
        }
        NormalAchievement.achievements.Add(this.id, this);
        if (!NormalAchievement.typeachievement.TryAdd(type, [this]))
        {
            var list = NormalAchievement.typeachievement[type];
            list.Add(this);
            NormalAchievement.typeachievement[type] = list;
        }
    }
    public void Updatestates(int addvalue = 1)
    {
        states += addvalue;
    }
    public void SetStates(int states, bool IsCompleted)
    {
        this.states = states;
        this.IsCompleted = IsCompleted;
    }
}