using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AmongUs.InnerNet.GameDataMessages;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using HarmonyLib;
using Hazel;
using Hazel.Udp;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using InnerNet;
using PowerTools;
using TownOfHost;
using TownOfHost.Attributes;
using TownOfHost.Modules;
using TownOfHost.Patches.ISystemType;
using TownOfHost.Roles.Core;
using UnityEngine;

namespace TownOfHost.Patches;

/// <summary>
/// ベント開閉アニメを全員（バニラ含む）から隠す。
/// 蓋の見た目抑制と、開閉RPCの送信・転送遮断だけを担当する。
/// </summary>
public static class HideVentAnimation
{
    static readonly Dictionary<int, List<ClosedVentSprite>> ClosedVentSprites = new();
    static readonly HashSet<IntPtr> DropWriters = new();
    static bool SendingStripped;
    static readonly HashSet<byte> HiddenFromOthers = new();
    static readonly HashSet<byte> ForcedInvisible = new();
    static readonly Dictionary<byte, int> HideEpoch = new();
    static readonly Dictionary<byte, Vector2> HideOrigin = new();
    static readonly Dictionary<byte, int> LastVentId = new();
    static readonly Dictionary<byte, float> ShowGraceUntil = new();
    static readonly Vector2 HiddenPos = new(50f, 50f);
    const float ShowGraceSeconds = 1.5f;
    static float LastHideSnap;
    static bool LoggedCache;
    internal static bool SuppressVentVfx;

    class ClosedVentSprite
    {
        public SpriteRenderer Rend;
        public Sprite Sprite;
        public Color Color;
    }

    [GameModuleInitializer]
    public static void Init()
    {
        ClosedVentSprites.Clear();
        DropWriters.Clear();
        SendingStripped = false;
        HiddenFromOthers.Clear();
        ForcedInvisible.Clear();
        HideEpoch.Clear();
        HideOrigin.Clear();
        LastVentId.Clear();
        ShowGraceUntil.Clear();
        LastHideSnap = 0f;
        SuppressVentVfx = false;
        LoggedCache = false;
    }

    public static bool ShouldHide()
    {
        return false;
    }

    public static bool IsVentAnimationRpc(byte callId)
        => callId is (byte)RpcCalls.EnterVent or (byte)RpcCalls.ExitVent or (byte)RpcCalls.BootFromVent;

    public static void CacheAll()
    {
        if (ShipStatus.Instance?.AllVents == null) return;
        foreach (var vent in ShipStatus.Instance.AllVents)
            CacheOne(vent);
        if (LoggedCache) return;
        LoggedCache = true;
        Logger.Info($"ベント蓋キャッシュ数={ClosedVentSprites.Count} hide={ShouldHide()}", "VentLid");
    }

    public static void CacheOne(Vent vent)
    {
        if (vent == null) return;
        var list = new List<ClosedVentSprite>();
        foreach (var rend in EnumerateRenderers(vent))
        {
            if (rend == null || rend.sprite == null) continue;
            if (list.Any(x => x.Rend == rend)) continue;
            list.Add(new ClosedVentSprite { Rend = rend, Sprite = rend.sprite, Color = rend.color });
        }
        ClosedVentSprites[vent.Id] = list;
    }

    static IEnumerable<SpriteRenderer> EnumerateRenderers(Vent vent)
    {
        if (vent.myRend != null) yield return vent.myRend;
        foreach (var rend in vent.GetComponentsInChildren<SpriteRenderer>(true))
            yield return rend;
    }

    static void FreezeAnim(SpriteAnim anim)
    {
        if (anim == null) return;
        try
        {
            anim.enabled = true;
            anim.SetNormalizedTime(0f);
            anim.Stop();
            anim.Pause();
        }
        catch { }
        anim.enabled = false;
    }

    public static void ApplyLidVisuals()
    {
        if (!ShouldHide()) return;
        if (ShipStatus.Instance?.AllVents == null) return;
        if (ClosedVentSprites.Count == 0) CacheAll();

        foreach (var vent in ShipStatus.Instance.AllVents)
        {
            if (vent == null) continue;
            vent.EnterVentAnim = null;
            vent.ExitVentAnim = null;
            FreezeAnim(vent.myAnim);
            if (vent.myAnim != null)
            {
                var lidAnimator = vent.myAnim.GetComponent<Animator>();
                if (lidAnimator != null)
                {
                    lidAnimator.speed = 0f;
                    lidAnimator.enabled = false;
                }
            }
            foreach (var anim in vent.GetComponentsInChildren<SpriteAnim>(true))
                FreezeAnim(anim);
            if (!ClosedVentSprites.TryGetValue(vent.Id, out var cached)) continue;
            foreach (var item in cached)
            {
                if (item.Rend == null) continue;
                item.Rend.sprite = item.Sprite;
                item.Rend.color = item.Color;
            }
        }
    }

    public static bool IsVentLidAnimator(SpriteAnim anim)
    {
        if (anim == null || ShipStatus.Instance?.AllVents == null) return false;
        var tr = anim.transform;
        foreach (var vent in ShipStatus.Instance.AllVents)
        {
            if (vent == null) continue;
            if (vent.myAnim == anim) return true;
            if (tr != null && (tr == vent.transform || tr.IsChildOf(vent.transform))) return true;
        }
        return false;
    }

    public static Il2CppSystem.Collections.IEnumerator EmptyEnumerator()
    {
        static IEnumerator Dummy() { yield break; }
        return Dummy().WrapToIl2Cpp();
    }

    public static bool ShouldKeepHidden(PlayerControl player)
        => player != null && HiddenFromOthers.Contains(player.PlayerId);

    public static void NoteVent(byte playerId, int ventId)
    {
        if (ventId >= 0) LastVentId[playerId] = ventId;
    }

    static void SetBodyHidden(PlayerControl player, bool hidden)
    {
        if (player == null) return;
        player.Visible = !hidden;
        try
        {
            if (player.Collider != null)
                player.Collider.enabled = true;
        }
        catch { }
    }

    public static void SetBodyHiddenForAnimation(PlayerControl player) => SetBodyHidden(player, true);

    public static void HideFromOthers(PlayerControl player, bool fromEnter = false)
    {
        if (!ShouldHide() || player == null) return;
        var id = player.PlayerId;
        if (!fromEnter && ShowGraceUntil.TryGetValue(id, out var until) && Time.time < until)
            return;
        if (fromEnter) ShowGraceUntil.Remove(id);

        SetBodyHidden(player, true);
        ForcedInvisible.Add(id);
        RememberVentAndOrigin(player);
        if (!AmongUsClient.Instance.AmHost) return;
        if (!HiddenFromOthers.Add(id)) return;
        HideEpoch[id] = HideEpoch.TryGetValue(id, out var epoch) ? epoch + 1 : 1;
        SnapAwayVanilla(player);
        Logger.Info($"隠す player={id} origin={player.transform.position}", "VentLid");
    }

    public static void ShowToOthers(PlayerControl player)
    {
        if (player == null) return;
        SetBodyHidden(player, false);
        ForcedInvisible.Remove(player.PlayerId);
        var id = player.PlayerId;
        var wasHidden = HiddenFromOthers.Remove(id);
        if (!AmongUsClient.Instance.AmHost) return;
        var hasSaved = HideOrigin.ContainsKey(id) || LastVentId.ContainsKey(id);
        if (!wasHidden && (InShowGrace(id) || !hasSaved)) return;
        ShowGraceUntil[id] = Time.time + ShowGraceSeconds;
        var pos = GetRestorePos(player);
        HideOrigin.Remove(id);
        LastVentId.Remove(id);
        SnapToAll(player, pos);
        Logger.Info($"元に戻す player={id} pos={pos}", "VentLid");
    }

    public static void RevealAll()
    {
        if (!AmongUsClient.Instance.AmHost) return;
        foreach (var id in HiddenFromOthers.ToArray())
        {
            var pc = PlayerCatch.GetPlayerById(id);
            if (pc != null) ShowToOthers(pc);
        }
        HiddenFromOthers.Clear();
    }

    public static void RefreshHiddenPlayers()
    {
        if (!ShouldHide() || !AmongUsClient.Instance.AmHost) return;
        if (GameStates.IsMeeting || GameStates.CalledMeeting)
        {
            RevealAll();
            return;
        }
        if (Time.time - LastHideSnap < 0.35f) return;
        LastHideSnap = Time.time;
        foreach (var id in HiddenFromOthers.ToArray())
        {
            var pc = PlayerCatch.GetPlayerById(id);
            if (pc == null || pc.Data == null || pc.Data.IsDead || pc.Data.Disconnected)
            {
                HiddenFromOthers.Remove(id);
                continue;
            }
            SetBodyHidden(pc, true);
            SnapAwayVanilla(pc);
        }
    }

    public static void SyncInVentVisibility(PlayerControl player)
    {
        if (!ShouldHide() || player == null) return;
        if (GameStates.IsMeeting || GameStates.CalledMeeting)
        {
            if (!player.inVent) SetBodyHidden(player, false);
            return;
        }
        if (ShouldKeepHidden(player) || (player.inVent && !InShowGrace(player.PlayerId)))
            HideFromOthers(player);
    }

    static bool InShowGrace(byte playerId)
        => ShowGraceUntil.TryGetValue(playerId, out var until) && Time.time < until;

    static bool IsOffMap(Vector2 pos)
        => Mathf.Abs(pos.x) >= 45f || Mathf.Abs(pos.y) >= 45f;

    static void RememberVentAndOrigin(PlayerControl player)
    {
        var id = player.PlayerId;
        if (VentilationSystemUpdateSystemPatch.NowVentId.TryGetValue(id, out var vid))
            LastVentId[id] = vid;
        if (HideOrigin.ContainsKey(id)) return;
        Vector2 p = player.transform.position;
        if (!IsOffMap(p)) HideOrigin[id] = p;
    }

    static Vector2 GetRestorePos(PlayerControl player)
    {
        Vector2 p = player.transform.position;
        if (!IsOffMap(p)) return p;
        var id = player.PlayerId;
        if (HideOrigin.TryGetValue(id, out var origin) && !IsOffMap(origin))
            return origin;
        if (LastVentId.TryGetValue(id, out var ventId) && TryGetVentPosition(ventId, out var ventPos))
            return ventPos;
        if (VentilationSystemUpdateSystemPatch.NowVentId.TryGetValue(id, out var nowVent) && TryGetVentPosition(nowVent, out ventPos))
            return ventPos;
        return p;
    }

    static bool TryGetVentPosition(int ventId, out Vector2 pos)
    {
        pos = default;
        if (ShipStatus.Instance?.AllVents == null) return false;
        foreach (var vent in ShipStatus.Instance.AllVents)
        {
            if (vent == null || vent.Id != ventId) continue;
            pos = vent.transform.position;
            return true;
        }
        return false;
    }

    static Vector2 GetAdminPos(PlayerControl player)
    {
        var id = player.PlayerId;
        if (HideOrigin.TryGetValue(id, out var origin) && !IsOffMap(origin))
            return origin;
        Vector2 p = player.transform.position;
        if (!IsOffMap(p)) return p;
        if (LastVentId.TryGetValue(id, out var ventId) && TryGetVentPosition(ventId, out var ventPos))
            return ventPos;
        if (VentilationSystemUpdateSystemPatch.NowVentId.TryGetValue(id, out var nowVent) && TryGetVentPosition(nowVent, out ventPos))
            return ventPos;
        return p;
    }

    static SystemTypes GetRoomId(Vector2 pos)
    {
        if (ShipStatus.Instance?.AllRooms == null) return SystemTypes.Hallway;
        foreach (var room in ShipStatus.Instance.AllRooms)
        {
            if (room == null || room.roomArea == null || room.RoomId == SystemTypes.Hallway) continue;
            if (room.roomArea.OverlapPoint(pos)) return room.RoomId;
        }
        return SystemTypes.Hallway;
    }

    public static void AddHiddenPlayersToAdmin(SortedDictionary<SystemTypes, AdminProvider.AdminEntry> allAdmins, HashSet<int> countedPlayers)
    {
        if (!ShouldHide() || allAdmins == null || countedPlayers == null) return;
        foreach (var id in HiddenFromOthers.ToArray())
        {
            var pc = PlayerCatch.GetPlayerById(id);
            if (pc == null || pc.Data == null || pc.Data.IsDead) continue;
            if (!countedPlayers.Add(pc.PlayerId)) continue;
            var room = GetRoomId(GetAdminPos(pc));
            if (room == SystemTypes.Hallway || !allAdmins.TryGetValue(room, out var entry)) continue;
            allAdmins[room] = entry with
            {
                TotalPlayers = entry.TotalPlayers + 1,
                NumImpostors = entry.NumImpostors + (pc.Is(CustomRoleTypes.Impostor) ? 1 : 0),
            };
        }
    }

    public static void FixAdminCounts(MapCountOverlay overlay)
    {
        if (!ShouldHide() || overlay?.CountAreas == null) return;
        if (Utils.IsActive(SystemTypes.Comms)) return;
        if (HiddenFromOthers.Count == 0) return;
        var admin = AdminProvider.CalculateAdmin();
        foreach (var area in overlay.CountAreas)
        {
            if (area == null) continue;
            if (!admin.TryGetValue(area.RoomType, out var entry)) continue;
            area.UpdateCount(entry.TotalPlayers);
        }
    }

    static void SnapAwayVanilla(PlayerControl player) => SnapToVanilla(player, HiddenPos);

    static void SnapToAll(PlayerControl player, Vector2 position)
    {
        var net = player?.NetTransform;
        if (net == null || AmongUsClient.Instance == null) return;
        var sid = (ushort)(net.lastSequenceId + 128);
        try { net.SnapTo(position, sid); } catch { }
        var sendSid = (ushort)(net.lastSequenceId + 2);
        var writer = AmongUsClient.Instance.StartRpcImmediately(net.NetId, (byte)RpcCalls.SnapTo, SendOption.Reliable, -1);
        NetHelpers.WriteVector2(position, writer);
        writer.Write(sendSid);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    static void SnapToVanilla(PlayerControl player, Vector2 position)
    {
        if (player?.NetTransform == null || AmongUsClient.Instance == null) return;
        var net = player.NetTransform;
        var sid = (ushort)(net.lastSequenceId + 128);
        foreach (var seer in PlayerCatch.AllPlayerControls)
        {
            if (seer == null || seer.PlayerId == player.PlayerId || seer.IsModClient()) continue;
            var clientId = seer.GetClientId();
            if (clientId < 0) continue;
            var writer = AmongUsClient.Instance.StartRpcImmediately(net.NetId, (byte)RpcCalls.SnapTo, SendOption.Reliable, clientId);
            NetHelpers.WriteVector2(position, writer);
            writer.Write(sid);
            AmongUsClient.Instance.FinishRpcImmediately(writer);
        }
    }

    public static bool PacketContainsVentRpc(MessageWriter msg)
    {
        if (msg == null) return false;
        return TryReadVentRpc(msg.ToByteArray(false));
    }

    static bool TryReadVentRpc(Il2CppStructArray<byte> data)
    {
        if (data == null || data.Length < 4) return false;
        MessageReader reader = null;
        try
        {
            reader = MessageReader.Get(data);
            while (reader.Position < reader.Length)
            {
                var part = reader.ReadMessage();
                if (part.Tag is 5 or 6)
                {
                    if (part.BytesRemaining >= 4) part.ReadInt32();
                    if (part.Tag == 6 && part.BytesRemaining > 0) part.ReadPackedInt32();
                    if (ReaderContainsVentRpc(part)) return true;
                    continue;
                }
                if (IsVentRpcBody(part)) return true;
            }
        }
        catch
        {
            return false;
        }
        finally
        {
            reader?.Recycle();
        }
        return false;
    }

    public static bool IncomingContainsVentRpc(MessageReader reader)
    {
        if (reader == null) return false;
        var copy = MessageReader.Get(reader);
        try
        {
            if (copy.BytesRemaining >= 4) copy.ReadInt32();
            if (reader.Tag == 6 && copy.BytesRemaining > 0) copy.ReadPackedInt32();
            return ReaderContainsVentRpc(copy);
        }
        catch
        {
            return false;
        }
        finally
        {
            copy?.Recycle();
        }
    }

    static bool ReaderContainsVentRpc(MessageReader reader)
    {
        while (reader.Position < reader.Length)
        {
            var sub = reader.ReadMessage();
            if (IsVentRpcBody(sub)) return true;
        }
        return false;
    }

    static bool IsVentRpcBody(MessageReader sub)
    {
        if (sub == null) return false;
        var pos = sub.Position;
        try
        {
            if (sub.Tag != 2 && sub.Tag != (byte)GameDataTypes.RpcFlag) return false;
            if (sub.BytesRemaining < 1) return false;
            sub.ReadPackedUInt32();
            if (sub.BytesRemaining < 1) return false;
            return IsVentAnimationRpc(sub.ReadByte());
        }
        catch
        {
            return false;
        }
        finally
        {
            sub.Position = pos;
        }
    }

    static void CopyHazelMessage(MessageWriter writer, MessageReader reader)
    {
        writer.Write((ushort)reader.Length);
        writer.Write(reader.Tag);
        if (reader.Length > 0)
            writer.Write(reader.ReadBytes(reader.Length));
    }

    public static bool TryCreateStrippedWriter(MessageWriter msg, out MessageWriter stripped)
    {
        stripped = null;
        if (msg == null) return false;
        MessageReader reader = null;
        MessageWriter writer = null;
        var removed = 0;
        try
        {
            var data = msg.ToByteArray(false);
            if (data == null || data.Length < 4) return false;
            reader = MessageReader.Get(data);
            writer = MessageWriter.Get(msg.SendOption);
            while (reader.Position < reader.Length)
            {
                var part = reader.ReadMessage();
                if (part.Tag is 5 or 6)
                {
                    if (part.BytesRemaining < 4) return false;
                    var gameId = part.ReadInt32();
                    var clientId = -1;
                    if (part.Tag == 6 && part.BytesRemaining > 0)
                        clientId = part.ReadPackedInt32();
                    var kept = new List<MessageReader>();
                    while (part.Position < part.Length)
                    {
                        var sub = part.ReadMessage();
                        if (IsVentRpcBody(sub))
                        {
                            removed++;
                            continue;
                        }
                        kept.Add(sub);
                    }
                    if (kept.Count == 0) continue;
                    writer.StartMessage(part.Tag);
                    writer.Write(gameId);
                    if (part.Tag == 6) writer.WritePacked(clientId);
                    foreach (var sub in kept)
                        CopyHazelMessage(writer, sub);
                    writer.EndMessage();
                    continue;
                }
                if (IsVentRpcBody(part))
                {
                    removed++;
                    continue;
                }
                CopyHazelMessage(writer, part);
            }
            if (removed <= 0)
            {
                writer.Recycle();
                writer = null;
                return false;
            }
            stripped = writer;
            writer = null;
            return true;
        }
        catch (Exception ex)
        {
            Logger.Exception(ex, "VentLid");
            return false;
        }
        finally
        {
            reader?.Recycle();
            writer?.Recycle();
        }
    }

    public static bool TrySendWithoutVentRpcs(Connection connection, MessageWriter msg, out SendErrors result)
    {
        result = SendErrors.None;
        if (SendingStripped || connection == null || msg == null || !ShouldHide()) return false;
        if (!PacketContainsVentRpc(msg)) return false;
        if (!TryCreateStrippedWriter(msg, out var stripped))
        {
            Logger.Info($"開閉RPCを含む送信を遮断 len={msg.Length}", "VentLid");
            return true;
        }
        Logger.Info($"開閉RPCを除いて送信 len={msg.Length}->{stripped.Length}", "VentLid");
        if (stripped.Length <= 0)
        {
            stripped.Recycle();
            return true;
        }
        SendingStripped = true;
        try
        {
            result = connection.Send(stripped);
        }
        finally
        {
            SendingStripped = false;
            stripped.Recycle();
        }
        return true;
    }

    public static string GetMessageTypeName(object message)
    {
        if (message == null) return "null";
        try
        {
            if (message is Il2CppSystem.Object il2)
            {
                var n = il2.GetIl2CppType()?.Name;
                if (!string.IsNullOrEmpty(n)) return n;
            }
        }
        catch { }
        return message.GetType().Name;
    }

    public static bool ShouldDropQueuedMessage(object message)
    {
        if (!ShouldHide() || message == null) return false;
        try
        {
            if (message is BaseRpcMessage brpc)
                return IsVentAnimationRpc((byte)brpc.RpcType);
            if (message is Il2CppObjectBase ob)
            {
                var rpc = ob.TryCast<BaseRpcMessage>();
                if (rpc != null) return IsVentAnimationRpc((byte)rpc.RpcType);
            }
            var name = GetMessageTypeName(message);
            return name is "RpcEnterVentMessage" or "RpcExitVentMessage" or "RpcBootFromVentMessage"
                || name.Contains("EnterVent", StringComparison.OrdinalIgnoreCase)
                || name.Contains("ExitVent", StringComparison.OrdinalIgnoreCase)
                || name.Contains("BootFromVent", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static void RemoveQueuedVentMessages(Il2CppSystem.Collections.Generic.Queue<IGameDataMessage> queue)
    {
        if (!ShouldHide() || queue == null) return;
        try
        {
            var n = queue.Count;
            if (n <= 0) return;
            var kept = new List<IGameDataMessage>(n);
            for (var i = 0; i < n; i++)
            {
                var msg = queue.Dequeue();
                if (ShouldDropQueuedMessage(msg))
                {
                    Logger.Info($"送信キューから開閉RPCを除外 {GetMessageTypeName(msg)}", "VentLid");
                    continue;
                }
                kept.Add(msg);
            }
            foreach (var msg in kept)
                queue.Enqueue(msg);
        }
        catch (Exception ex)
        {
            Logger.Exception(ex, "VentLid");
        }
    }

    public static void MarkWriterDrop(MessageWriter writer)
    {
        if (writer != null) DropWriters.Add(writer.Pointer);
    }

    public static bool TryDropWriter(MessageWriter writer)
    {
        if (writer == null) return false;
        if (!DropWriters.Remove(writer.Pointer)) return false;
        Logger.Info("開閉RPCの直接送信を遮断", "VentLid");
        writer.Recycle();
        return true;
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.CoEnterVent))]
class HideVentCoEnterPatch
{
    public static void Prefix(PlayerPhysics __instance, [HarmonyArgument(0)] int id)
    {
        if (!HideVentAnimation.ShouldHide()) return;
        Logger.Info($"CoEnterVent player={__instance?.myPlayer?.PlayerId} ventId={id}", "VentLid");
        if (__instance?.myPlayer != null) HideVentAnimation.NoteVent(__instance.myPlayer.PlayerId, id);
        HideVentAnimation.HideFromOthers(__instance?.myPlayer, true);
        HideVentAnimation.ApplyLidVisuals();
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.CoExitVent))]
class HideVentCoExitPatch
{
    public static void Prefix(PlayerPhysics __instance, [HarmonyArgument(0)] int id)
    {
        if (!HideVentAnimation.ShouldHide()) return;
        Logger.Info($"CoExitVent player={__instance?.myPlayer?.PlayerId} ventId={id}", "VentLid");
        if (__instance?.myPlayer != null) HideVentAnimation.NoteVent(__instance.myPlayer.PlayerId, id);
        HideVentAnimation.ShowToOthers(__instance?.myPlayer);
        HideVentAnimation.ApplyLidVisuals();
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.RpcEnterVent))]
class HideVentRpcEnterPatch
{
    public static bool Prefix(PlayerPhysics __instance, [HarmonyArgument(0)] int ventId, ref bool __runOriginal)
    {
        if (!HideVentAnimation.ShouldHide()) return true;
        Logger.Info($"RpcEnterVent を送らずローカル処理 ventId={ventId} player={__instance?.myPlayer?.PlayerId}", "VentLid");
        HideVentAnimation.ApplyLidVisuals();
        if (AmongUsClient.Instance.AmClient)
        {
            __instance.StopAllCoroutines();
            __instance.StartCoroutine(__instance.CoEnterVent(ventId));
        }
        HideVentAnimation.HideFromOthers(__instance.myPlayer, true);
        __runOriginal = false;
        return false;
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.RpcExitVent))]
class HideVentRpcExitPatch
{
    public static bool Prefix(PlayerPhysics __instance, [HarmonyArgument(0)] int ventId, ref bool __runOriginal)
    {
        if (!HideVentAnimation.ShouldHide()) return true;
        HideVentAnimation.ApplyLidVisuals();
        if (AmongUsClient.Instance.AmClient)
        {
            __instance.StopAllCoroutines();
            __instance.StartCoroutine(__instance.CoExitVent(ventId));
        }
        HideVentAnimation.ShowToOthers(__instance.myPlayer);
        __runOriginal = false;
        return false;
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.RpcBootFromVent))]
class HideVentRpcBootPatch
{
    public static bool Prefix(PlayerPhysics __instance, [HarmonyArgument(0)] int ventId, ref bool __runOriginal)
    {
        if (!HideVentAnimation.ShouldHide()) return true;
        HideVentAnimation.ApplyLidVisuals();
        if (AmongUsClient.Instance.AmClient)
            __instance.BootFromVent(ventId);
        HideVentAnimation.ShowToOthers(__instance.myPlayer);
        __runOriginal = false;
        return false;
    }
}

[HarmonyPatch(typeof(Vent), nameof(Vent.EnterVent))]
class HideVentEnterLidPatch
{
    public static bool Prefix(Vent __instance, PlayerControl pc)
    {
        if (!HideVentAnimation.ShouldHide()) return true;
        if (pc != null && pc.AmOwner)
        {
            __instance.SetButtons(true);
            Vent.currentVent = __instance;
        }
        HideVentAnimation.ApplyLidVisuals();
        return false;
    }
}

[HarmonyPatch(typeof(Vent), nameof(Vent.ExitVent))]
class HideVentExitLidPatch
{
    public static bool Prefix(Vent __instance, PlayerControl pc)
    {
        if (!HideVentAnimation.ShouldHide()) return true;
        if (pc != null && pc.AmOwner)
        {
            __instance.SetButtons(false);
            if (Vent.currentVent == __instance) Vent.currentVent = null;
        }
        HideVentAnimation.ApplyLidVisuals();
        return false;
    }
}

[HarmonyPatch]
class HideVentSpriteAnimPatch
{
    static IEnumerable<MethodBase> TargetMethods()
        => typeof(SpriteAnim).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(m => m.Name == nameof(SpriteAnim.Play));

    public static bool Prefix(SpriteAnim __instance)
        => !HideVentAnimation.ShouldHide() || !HideVentAnimation.IsVentLidAnimator(__instance);
}

[HarmonyPatch(typeof(PlayerAnimations), nameof(PlayerAnimations.CoPlayEnterVentAnimation))]
class HideVentPlayerEnterAnimPatch
{
    public static bool Prefix(PlayerAnimations __instance, int numFramesUntilDisappearance, ref Il2CppSystem.Collections.IEnumerator __result)
    {
        if (!HideVentAnimation.ShouldHide()) return true;
        var pc = __instance.GetComponentInParent<PlayerControl>() ?? __instance.GetComponent<PlayerControl>();
        HideVentAnimation.HideFromOthers(pc, true);
        HideVentAnimation.ApplyLidVisuals();
        __result = HideVentAnimation.EmptyEnumerator();
        return false;
    }
}

[HarmonyPatch(typeof(PlayerAnimations), nameof(PlayerAnimations.CoPlayExitVentAnimation))]
class HideVentPlayerExitAnimPatch
{
    public static bool Prefix(PlayerAnimations __instance, ref Il2CppSystem.Collections.IEnumerator __result)
    {
        if (!HideVentAnimation.ShouldHide()) return true;
        var pc = __instance.GetComponentInParent<PlayerControl>();
        if (pc != null)
            HideVentAnimation.ShowToOthers(pc);
        HideVentAnimation.ApplyLidVisuals();
        __result = HideVentAnimation.EmptyEnumerator();
        return false;
    }
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.StartRpcImmediately))]
class HideVentStartRpcPatch
{
    public static void Prefix(byte callId, int targetClientId, ref bool __state)
    {
        __state = HideVentAnimation.ShouldHide()
            && HideVentAnimation.IsVentAnimationRpc(callId);
    }
    public static void Postfix(MessageWriter __result, bool __state)
    {
        if (__state) HideVentAnimation.MarkWriterDrop(__result);
    }
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.FinishRpcImmediately))]
class HideVentFinishRpcPatch
{
    public static bool Prefix(MessageWriter msg)
        => !HideVentAnimation.TryDropWriter(msg);
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.LateBroadcastReliableMessage))]
[HarmonyPriority(Priority.First)]
class HideVentLateBroadcastReliablePatch
{
    public static bool Prefix(IGameDataMessage rpcMessage, ref bool __runOriginal)
    {
        if (!HideVentAnimation.ShouldDropQueuedMessage(rpcMessage)) return true;
        Logger.Info($"LateBroadcastReliable で開閉RPCを遮断 {HideVentAnimation.GetMessageTypeName(rpcMessage)}", "VentLid");
        __runOriginal = false;
        return false;
    }
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.LateBroadcastUnreliableMessage))]
[HarmonyPriority(Priority.First)]
class HideVentLateBroadcastUnreliablePatch
{
    public static bool Prefix(IGameDataMessage rpcMessage, ref bool __runOriginal)
    {
        if (!HideVentAnimation.ShouldDropQueuedMessage(rpcMessage)) return true;
        Logger.Info($"LateBroadcastUnreliable で開閉RPCを遮断 {HideVentAnimation.GetMessageTypeName(rpcMessage)}", "VentLid");
        __runOriginal = false;
        return false;
    }
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.PackAndSendQueuedMessages))]
[HarmonyPriority(Priority.First)]
class HideVentQueuePatch
{
    public static void Prefix(Il2CppSystem.Collections.Generic.Queue<IGameDataMessage> queue, SendOption sendOption, ref bool thereAreQueuedMessagesLeft)
        => HideVentAnimation.RemoveQueuedVentMessages(queue);
}

[HarmonyPatch(typeof(Connection), nameof(Connection.Send))]
[HarmonyPriority(Priority.First)]
class HideVentConnectionSendPatch
{
    public static bool Prefix(Connection __instance, MessageWriter msg, ref SendErrors __result, ref bool __runOriginal)
    {
        if (!HideVentAnimation.TrySendWithoutVentRpcs(__instance, msg, out var result)) return true;
        __result = result;
        __runOriginal = false;
        return false;
    }
}

[HarmonyPatch(typeof(UdpConnection), nameof(UdpConnection.Send))]
[HarmonyPriority(Priority.First)]
class HideVentUdpSendPatch
{
    public static bool Prefix(UdpConnection __instance, MessageWriter msg, ref SendErrors __result, ref bool __runOriginal)
    {
        if (!HideVentAnimation.TrySendWithoutVentRpcs(__instance, msg, out var result)) return true;
        __result = result;
        __runOriginal = false;
        return false;
    }
}

[HarmonyPatch(typeof(InnerNetServer), nameof(InnerNetServer.Broadcast))]
[HarmonyPriority(Priority.First)]
class HideVentServerBroadcastPatch
{
    public static void Prefix(ref MessageWriter msg, ref MessageWriter __state)
    {
        __state = null;
        if (!HideVentAnimation.ShouldHide() || msg == null) return;
        if (!HideVentAnimation.PacketContainsVentRpc(msg)) return;
        if (HideVentAnimation.TryCreateStrippedWriter(msg, out var stripped))
        {
            Logger.Info($"ローカル転送から開閉RPCを除外 len={msg.Length}->{stripped.Length}", "VentLid");
            __state = stripped;
            msg = stripped;
            return;
        }
        stripped = MessageWriter.Get(msg.SendOption);
        Logger.Info($"ローカル転送の開閉RPCを遮断 len={msg.Length}", "VentLid");
        __state = stripped;
        msg = stripped;
    }

    public static void Postfix(MessageWriter __state)
        => __state?.Recycle();
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.HandleMessage))]
[HarmonyPriority(Priority.First)]
class HideVentHandleMessagePatch
{
    public static bool Prefix(InnerNetClient __instance, MessageReader reader, SendOption sendOption, ref bool __runOriginal)
    {
        if (!HideVentAnimation.ShouldHide() || __instance == null || !__instance.AmHost) return true;
        if (reader == null || reader.Tag is not (5 or 6)) return true;
        if (!HideVentAnimation.IncomingContainsVentRpc(reader)) return true;

        Logger.Info($"開閉RPCを受信のみ行い転送しない Tag={reader.Tag}", "VentLid");
        var copy = MessageReader.Get(reader);
        try
        {
            if (copy.BytesRemaining >= 4) copy.ReadInt32();
            if (reader.Tag == 6 && copy.BytesRemaining > 0) copy.ReadPackedInt32();
            __instance.HandleGameData(copy);
        }
        catch (Exception ex)
        {
            Logger.Exception(ex, "VentLid");
            return true;
        }
        reader.Position = reader.Length;
        __runOriginal = false;
        return false;
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.HandleRpc))]
class HideVentHandleRpcPatch
{
    public static void Postfix(PlayerPhysics __instance, [HarmonyArgument(0)] byte callId)
    {
        if (!HideVentAnimation.IsVentAnimationRpc(callId)) return;
        HideVentAnimation.ApplyLidVisuals();
        var physics = __instance;
        var pc = physics?.myPlayer;
        if (pc == null) return;
        if (callId == (byte)RpcCalls.EnterVent) HideVentAnimation.HideFromOthers(pc, true);
        else HideVentAnimation.ShowToOthers(pc);
    }
}

[HarmonyPatch(typeof(PlayerPhysics._CoEnterVent_d__47), nameof(PlayerPhysics._CoEnterVent_d__47.MoveNext))]
class HideVentEnterMoveNextPatch
{
    public static void Prefix() => HideVentAnimation.SuppressVentVfx = true;
    public static void Postfix()
    {
        HideVentAnimation.SuppressVentVfx = false;
        if (HideVentAnimation.ShouldHide())
            HideVentAnimation.ApplyLidVisuals();
    }
}

[HarmonyPatch(typeof(PlayerPhysics._CoExitVent_d__48), nameof(PlayerPhysics._CoExitVent_d__48.MoveNext))]
class HideVentExitMoveNextPatch
{
    public static void Prefix() => HideVentAnimation.SuppressVentVfx = true;
    public static void Postfix()
    {
        HideVentAnimation.SuppressVentVfx = false;
        if (HideVentAnimation.ShouldHide())
            HideVentAnimation.ApplyLidVisuals();
    }
}

[HarmonyPatch(typeof(MapCountOverlay), nameof(MapCountOverlay.Update))]
[HarmonyPriority(Priority.Last)]
class HideVentAdminCountPatch
{
    public static void Postfix(MapCountOverlay __instance)
        => HideVentAnimation.FixAdminCounts(__instance);
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.LateUpdate))]
class HideVentLateUpdatePatch
{
    public static void Postfix(PlayerPhysics __instance)
    {
        if (!HideVentAnimation.ShouldHide() || __instance?.myPlayer == null) return;
        HideVentAnimation.SyncInVentVisibility(__instance.myPlayer);
        if (__instance.myPlayer.AmOwner)
        {
            HideVentAnimation.ApplyLidVisuals();
            HideVentAnimation.RefreshHiddenPlayers();
        }
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.HandleAnimation))]
class HideVentHandleAnimationPatch
{
    public static bool Prefix(PlayerPhysics __instance, bool amDead)
    {
        if (!HideVentAnimation.ShouldHide()) return true;
        var pc = __instance?.myPlayer;
        if (pc == null || !HideVentAnimation.ShouldKeepHidden(pc)) return true;
        HideVentAnimation.SetBodyHiddenForAnimation(pc);
        HideVentAnimation.ApplyLidVisuals();
        return false;
    }
}

[HarmonyPatch(typeof(CustomNetworkTransform), nameof(CustomNetworkTransform.IsInMiddleOfAnimationThatMakesPlayerInvisible))]
class HideVentInvisibleAnimPatch
{
    public static void Postfix(CustomNetworkTransform __instance, ref bool __result)
    {
        if (__result || !HideVentAnimation.ShouldHide() || __instance == null) return;
        var pc = __instance.myPlayer ?? __instance.GetComponent<PlayerControl>() ?? __instance.GetComponentInParent<PlayerControl>();
        if (pc != null && HideVentAnimation.ShouldKeepHidden(pc))
            __result = true;
    }
}

[HarmonyPatch(typeof(Vent), nameof(Vent.Start))]
class HideVentCacheOnStartPatch
{
    public static void Postfix(Vent __instance)
    {
        HideVentAnimation.CacheOne(__instance);
        if (HideVentAnimation.ShouldHide())
            HideVentAnimation.ApplyLidVisuals();
    }
}

[HarmonyPatch(typeof(RoleEffectAnimation), nameof(RoleEffectAnimation.Play))]
class HideVentRoleEffectPatch
{
    public static void Postfix(RoleEffectAnimation __instance)
    {
        if (!HideVentAnimation.ShouldHide() || !HideVentAnimation.SuppressVentVfx) return;
        if (__instance == null) return;
        __instance.ToggleRenderer(false);
        if (__instance.Renderer != null) __instance.Renderer.enabled = false;
    }
}

[HarmonyPatch(typeof(VentilationSystem), nameof(VentilationSystem.PerformVentOp))]
class HideVentPerformOpPatch
{
    public static void Prefix(byte playerId, VentilationSystem.Operation op, byte ventId)
    {
        if (!HideVentAnimation.ShouldHide()) return;
        var pc = PlayerCatch.GetPlayerById(playerId);
        HideVentAnimation.NoteVent(playerId, ventId);
        if (op is VentilationSystem.Operation.Enter or VentilationSystem.Operation.Move)
            HideVentAnimation.HideFromOthers(pc, true);
        else if (op is VentilationSystem.Operation.Exit or VentilationSystem.Operation.BootImpostors)
            HideVentAnimation.ShowToOthers(pc);
        HideVentAnimation.ApplyLidVisuals();
    }
}

[HarmonyPatch(typeof(Vent), nameof(Vent.Use))]
class HideVentUsePatch
{
    public static void Postfix()
    {
        if (!HideVentAnimation.ShouldHide()) return;
        HideVentAnimation.ApplyLidVisuals();
        var user = PlayerControl.LocalPlayer;
        if (user != null && (user.inVent || user.walkingToVent))
            HideVentAnimation.HideFromOthers(user);
    }
}
