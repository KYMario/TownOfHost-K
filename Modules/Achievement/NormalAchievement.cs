using System.Collections.Generic;

namespace TownOfHost;

static class NormalAchievement
{
    public static Dictionary<int, Achievement> achievements = new();
    public static Dictionary<NormalAchievementType, List<Achievement>> typeachievement = new();
    [Attributes.PluginModuleInitializer]
    public static void Load()
    {
        // Mod 01
        new Achievement(NormalAchievementType.Standard1, 0, 1, 0, 3);
        new Achievement(NormalAchievementType.Standard1, 1, 1, 0, 0);
        new Achievement(NormalAchievementType.Standard1, 2, 1, 0, 0);
        new Achievement(NormalAchievementType.Standard1, 3, 1, 0, 1);
        new Achievement(NormalAchievementType.Standard1, 4, 1, 0, 1);
        new Achievement(NormalAchievementType.Standard1, 5, 1, 0, 2, true);
        new Achievement(NormalAchievementType.Standard1, 6, 1, 0, 2, true);
        new Achievement(NormalAchievementType.Standard1, 7, 1, 0, 2, true);
        new Achievement(NormalAchievementType.Standard1, 8, 1, 0, 2, true);
        new Achievement(NormalAchievementType.Standard1, 9, 1, 0, 3, true);
        new Achievement(NormalAchievementType.Standard1, 10, 1, 0, 3, true);

        new Achievement(NormalAchievementType.Standard1, 11, 1, 0, 0);
        new Achievement(NormalAchievementType.Standard1, 12, 1, 0, 0);
        new Achievement(NormalAchievementType.Standard1, 13, 1, 0, 1);
        new Achievement(NormalAchievementType.Standard1, 14, 1, 0, 2);
        new Achievement(NormalAchievementType.Standard1, 15, 1, 0, 3, true);

        // HnS
        new Achievement(NormalAchievementType.HideAndSeek, 0, 1, 0, 0);
        new Achievement(NormalAchievementType.HideAndSeek, 1, 1, 0, 0);
        new Achievement(NormalAchievementType.HideAndSeek, 2, 1, 0, 1);
        new Achievement(NormalAchievementType.HideAndSeek, 3, 1, 0, 2);
        new Achievement(NormalAchievementType.HideAndSeek, 4, 1, 0, 3, true);

        new Achievement(NormalAchievementType.HideAndSeek, 5, 1, 0, 0);
        new Achievement(NormalAchievementType.HideAndSeek, 6, 3, 0, 0);
        new Achievement(NormalAchievementType.HideAndSeek, 7, 10, 0, 1);
        new Achievement(NormalAchievementType.HideAndSeek, 8, 30, 0, 1);
        new Achievement(NormalAchievementType.HideAndSeek, 9, 50, 0, 2);

        new Achievement(NormalAchievementType.HideAndSeek, 10, 1, 0, 0);
        new Achievement(NormalAchievementType.HideAndSeek, 11, 3, 0, 0);
        new Achievement(NormalAchievementType.HideAndSeek, 12, 5, 0, 0);
        new Achievement(NormalAchievementType.HideAndSeek, 13, 10, 0, 1);
        new Achievement(NormalAchievementType.HideAndSeek, 14, 30, 0, 2);

        new Achievement(NormalAchievementType.HideAndSeek, 15, 5, 0, 0);
        new Achievement(NormalAchievementType.HideAndSeek, 16, 50, 0, 1);
        new Achievement(NormalAchievementType.HideAndSeek, 17, 100, 0, 2);

        // Sudden
        new Achievement(NormalAchievementType.SuddenDeath, 0, 1, 0, 0);
        new Achievement(NormalAchievementType.SuddenDeath, 1, 1, 0, 0);
        new Achievement(NormalAchievementType.SuddenDeath, 2, 1, 0, 1);
        new Achievement(NormalAchievementType.SuddenDeath, 3, 1, 0, 2);
        new Achievement(NormalAchievementType.SuddenDeath, 4, 1, 0, 3, true);

        new Achievement(NormalAchievementType.SuddenDeath, 5, 1, 0, 0);
        new Achievement(NormalAchievementType.SuddenDeath, 6, 1, 0, 1);
        new Achievement(NormalAchievementType.SuddenDeath, 7, 1, 0, 2);

        new Achievement(NormalAchievementType.SuddenDeath, 8, 1, 0, 0);
        new Achievement(NormalAchievementType.SuddenDeath, 9, 1, 0, 0);
        new Achievement(NormalAchievementType.SuddenDeath, 10, 1, 0, 0);
        new Achievement(NormalAchievementType.SuddenDeath, 11, 1, 0, 0);
        new Achievement(NormalAchievementType.SuddenDeath, 12, 1, 0, 0);

        //Task
        new Achievement(NormalAchievementType.TaskBattle, 0, 1, 0, 0);
        new Achievement(NormalAchievementType.TaskBattle, 1, 1, 0, 0);
        new Achievement(NormalAchievementType.TaskBattle, 2, 1, 0, 1);

        new Achievement(NormalAchievementType.TaskBattle, 3, 1, 0, 0);
        new Achievement(NormalAchievementType.TaskBattle, 4, 1, 0, 1);
        new Achievement(NormalAchievementType.TaskBattle, 5, 1, 0, 2);

        new Achievement(NormalAchievementType.TaskBattle, 6, 100, 0, 0);
        new Achievement(NormalAchievementType.TaskBattle, 7, 300, 0, 0);
        new Achievement(NormalAchievementType.TaskBattle, 8, 500, 0, 1);
        new Achievement(NormalAchievementType.TaskBattle, 9, 1000, 0, 2);
        new Achievement(NormalAchievementType.TaskBattle, 10, 2200, 0, 3, true);

        new Achievement(NormalAchievementType.TaskBattle, 11, 1, 0, 3, true);

        // MM
        new Achievement(NormalAchievementType.MurderMystery, 0, 1, 0, 0);
        new Achievement(NormalAchievementType.MurderMystery, 1, 1, 0, 0);
        new Achievement(NormalAchievementType.MurderMystery, 2, 1, 0, 1);

        new Achievement(NormalAchievementType.MurderMystery, 3, 1, 0, 0);
        new Achievement(NormalAchievementType.MurderMystery, 4, 5, 0, 0);
        new Achievement(NormalAchievementType.MurderMystery, 5, 50, 0, 1);

        new Achievement(NormalAchievementType.MurderMystery, 6, 1, 0, 0);
        new Achievement(NormalAchievementType.MurderMystery, 7, 3, 0, 1);
        new Achievement(NormalAchievementType.MurderMystery, 8, 30, 0, 2);

        //Killer
        new Achievement(NormalAchievementType.KillerRole1, 0, 1, 0, 0);
        new Achievement(NormalAchievementType.KillerRole1, 1, 1, 0, 0);
        new Achievement(NormalAchievementType.KillerRole1, 2, 1, 0, 0);
        new Achievement(NormalAchievementType.KillerRole1, 3, 1, 0, 1);
        new Achievement(NormalAchievementType.KillerRole1, 4, 1, 0, 2);
        new Achievement(NormalAchievementType.KillerRole1, 5, 1, 0, 3, true);

        new Achievement(NormalAchievementType.KillerRole1, 6, 1, 0, 0);

        new Achievement(NormalAchievementType.KillerRole1, 7, 1, 0, 0);
        new Achievement(NormalAchievementType.KillerRole1, 8, 1, 0, 1);
        new Achievement(NormalAchievementType.KillerRole1, 9, 1, 0, 2);

        new Achievement(NormalAchievementType.KillerRole1, 10, 3, 0, 0);
        new Achievement(NormalAchievementType.KillerRole1, 11, 3, 0, 0);
        new Achievement(NormalAchievementType.KillerRole1, 12, 3, 0, 0);

        new Achievement(NormalAchievementType.KillerRole1, 13, 1, 0, 1);
        new Achievement(NormalAchievementType.KillerRole1, 14, 1, 0, 2);

        new Achievement(NormalAchievementType.KillerRole1, 15, 1, 0, 0);

        new Achievement(NormalAchievementType.KillerRole1, 16, 1, 0, 0);
        new Achievement(NormalAchievementType.KillerRole1, 17, 1, 0, 1);
        new Achievement(NormalAchievementType.KillerRole1, 18, 1, 0, 2, true);

        new Achievement(NormalAchievementType.KillerRole1, 19, 1, 0, 2, true);

        //Imp
        new Achievement(NormalAchievementType.ImpostorRole1, 0, 1, 0, 0);
        new Achievement(NormalAchievementType.ImpostorRole1, 1, 1, 0, 0);
        new Achievement(NormalAchievementType.ImpostorRole1, 2, 1, 0, 0);
        new Achievement(NormalAchievementType.ImpostorRole1, 3, 1, 0, 1);
        new Achievement(NormalAchievementType.ImpostorRole1, 4, 1, 0, 2);

        new Achievement(NormalAchievementType.ImpostorRole1, 5, 1, 0, 1, true);

        new Achievement(NormalAchievementType.ImpostorRole1, 6, 1, 0, 0);
        new Achievement(NormalAchievementType.ImpostorRole1, 7, 1, 0, 1);
        new Achievement(NormalAchievementType.ImpostorRole1, 8, 1, 0, 0);

        //mad
        new Achievement(NormalAchievementType.MadmateRole1, 0, 1, 0, 0);
        new Achievement(NormalAchievementType.MadmateRole1, 1, 1, 0, 1);
        new Achievement(NormalAchievementType.MadmateRole1, 2, 1, 0, 2);

        new Achievement(NormalAchievementType.MadmateRole1, 3, 1, 0, 1);

        //crew
        new Achievement(NormalAchievementType.CrewmateRole1, 0, 1, 0, 0);
        new Achievement(NormalAchievementType.CrewmateRole1, 1, 1, 0, 0);
        new Achievement(NormalAchievementType.CrewmateRole1, 2, 1, 0, 0);
        new Achievement(NormalAchievementType.CrewmateRole1, 3, 1, 0, 1, true);
        new Achievement(NormalAchievementType.CrewmateRole1, 4, 1, 0, 2, true);

        new Achievement(NormalAchievementType.CrewmateRole1, 5, 1, 0, 0);
        new Achievement(NormalAchievementType.CrewmateRole1, 6, 1, 0, 0);
        new Achievement(NormalAchievementType.CrewmateRole1, 7, 1, 0, 1);
        new Achievement(NormalAchievementType.CrewmateRole1, 8, 1, 0, 0);
        new Achievement(NormalAchievementType.CrewmateRole1, 9, 1, 0, 2);

        //Neu
        new Achievement(NormalAchievementType.NeutralRole1, 0, 1, 0, 0);
        new Achievement(NormalAchievementType.NeutralRole1, 1, 1, 0, 0);
        new Achievement(NormalAchievementType.NeutralRole1, 2, 1, 0, 1);

        //other
        new Achievement(NormalAchievementType.Other, 0, 1, 0, 1);
        new Achievement(NormalAchievementType.Other, 1, 1, 0, 1);
        new Achievement(NormalAchievementType.Other, 2, 1, 0, 2);
        new Achievement(NormalAchievementType.Other, 3, 1, 0, 0);
    }

    public static string GetButtonName(this NormalAchievementType type)
    {
        return type switch
        {
            NormalAchievementType.Standard1 => $"<{Main.ModColor}>Standard</color>",
            NormalAchievementType.HideAndSeek => $"<#ff1919>Hide<#ffff00>And<#8cffff>Seek",
            NormalAchievementType.SuddenDeath => $"<#ff9966>SuddenDeath</color>",
            NormalAchievementType.TaskBattle => $"<#8cb8ff>TaskBattle</color>",
            NormalAchievementType.MurderMystery => $"<#1a389c>MurderMystery</color>",
            NormalAchievementType.KillerRole1 => $"<#e7959a>Killer</color>",
            NormalAchievementType.ImpostorRole1 => $"<#ff1919>Impostor</color>",
            NormalAchievementType.CrewmateRole1 => $"<#8cffff>Crewmate</color>",
            NormalAchievementType.MadmateRole1 => "<#ff7f50>Madmate</color>",
            NormalAchievementType.NeutralRole1 => "<#cccccc>Neutral</color>",
            NormalAchievementType.Other => $"<#17f7aa>Other</color>",
            _ => "",
        };
    }
}

public enum NormalAchievementType
{
    Standard1,
    HideAndSeek,
    SuddenDeath,
    TaskBattle,
    MurderMystery,
    KillerRole1,
    ImpostorRole1,
    MadmateRole1,
    CrewmateRole1,
    NeutralRole1,
    Other,
}