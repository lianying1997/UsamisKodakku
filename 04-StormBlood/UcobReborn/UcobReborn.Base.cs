using System;
using KodakkuAssist.Module.GameEvent;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent.Struct;
using KodakkuAssist.Module.Draw;
using KodakkuAssist.Data;
using KodakkuAssist.Module.Draw.Manager;
using KodakkuAssist.Module.GameOperate;
using KodakkuAssist.Module.GameEvent.Types;
using KodakkuAssist.Extensions;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Numerics;
using Newtonsoft.Json;
using System.Linq;
using System.Runtime.CompilerServices;
using Dalamud.Utility.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using Lumina.Excel.Sheets;

namespace UsamisKodakku.Scripts._04_StormBlood.UcobReborn;

[ScriptType(name: Name, territorys: [733], guid: "e2e37136-72a2-46b0-abc7-ade17da161b7",
    version: Version, author: "Usami", note: NoteStr, updateInfo: UpdateInfo)]

public partial class UcobReborn
{
    const string NoteStr =
        $"""
        {Version}
        基于 UCOB [巴哈姆特绝境战] 脚本的重置版。
        加了很多很多东西。
        原脚本作者：Joshua，Meva，KnightRider，Usami
        """;
    
    const string UpdateInfo =
        $"""
        {Version}
        1. 修复 P3E 黑球指路的索引越界报错
        2. 尝试修复双塔尼亚重开后不显示目标圈问题
        3. 拆分脚本方便开发
        """;

    private const string Name = "绝巴哈姆特 Reborn";
    private const string Version = "0.0.0.6";
    private const string DebugVersion = "g";
    private int _runId = 0;
    public const bool Debugging = false;
    
    public static readonly Vector3 Center = Vector3.Zero;
    
    private partial class RuntimeParams { }
    private RuntimeParams _ucob = new();
    private readonly PriorityDict _pd = new();
    private readonly object _stateLock = new();

    [UserSetting("特殊模式，含调用游戏原生特效的绘图")]
    public static bool SpecialMode { get; set; } = true;
    
    public void Init(ScriptAccessory sa)
    {
        int runId;
        lock (_stateLock)
        {
            runId = ++_runId;
            _ucob = new RuntimeParams();
            _pd.Init("P1黑球");
        }
        DrawTools.ResetLifecycle();
        sa.Method.RemoveDraw(".*");
        sa.Method.ClearFrameworkUpdateAction(this);
        sa.DebugMsg($"脚本 {Name} v{Version}{DebugVersion} 完成初始化，_runId {runId}");
        初始化双塔尼亚Async(sa, runId);
    }

    private async Task<bool> WaitUntilConditions(
        Func<bool>[] conditions,
        int timeoutMs = 2000,
        int intervalMs = 50)
    {
        var runId = _runId;
        if (intervalMs <= 0) throw new ArgumentOutOfRangeException(nameof(intervalMs));
        var remaining = timeoutMs;
        while (true)
        {
            lock (_stateLock)
            {
                if (_runId != runId) return false;
                if (conditions.All(condition => condition()))
                    return true;
            }
            if (remaining <= 0) return false;
            var delay = Math.Min(remaining, intervalMs);
            await Task.Delay(delay);
            remaining -= delay;
        }
    }

    #region 测试项

    [ScriptMethod(name: "———————— 《测试项》 ————————",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: Debugging)]
    public void 测试项分割线(Event ev, ScriptAccessory sa)
    {
        sa.DebugMsg($"Hello Koda! {Name}");
    }
    
    [ScriptMethod(name: "拉怪位置",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: Debugging)]
    public void 拉怪位置(Event ev, ScriptAccessory sa)
    {
        _ucob.求解拉怪位置();
        
        for (int i = 0; i < 2; i++)
        {
            if (!Debugging && sa.GetMyIndex() != i) continue;
            sa.DrawGuidance(sa.Data.PartyList[i], _ucob.拉怪位置, 0, 5000,
                $"P4_{_ucob.当前阶段}_拉怪位置", sa.Data.DefaultSafeColor);
        }

        var color = new Vector4(1f, 0.5f, 0.5f, 0.75f);
        sa.DrawCircle(_ucob.拉怪位置, 0, 5000, $"P4_{_ucob.当前阶段}_拉怪位置", 1f, color);

        执行分散方向绘图(sa, 0, 5000);
    }
    
    [ScriptMethod(name: "测试模板",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:26071"],
        userControl: Debugging)]
    public void 测试模板(Event ev, ScriptAccessory sa)
    {
        sa.DebugMsg($"hello1");
        lock (_stateLock)
        {
            _ucob.P3F.塔头标偏移++;
            sa.DrawCountDown(ev.TargetPosition, 2000, iconScale: 1f, objIdBias: _ucob.P3F.塔头标偏移);
            if (_ucob.P3F.塔头标偏移 > 4) return;
            sa.DrawLockOn(ev.TargetPosition, 1, 1000, 4000, iconScale: 4f, objIdBias: _ucob.P3F.塔头标偏移);
        }
    }
    
    #endregion 测试项
}

#region 优先级字典
internal class PriorityEntry
{
    public int Key { get; init; }
    public string Name { get; set; } = "";
    public int Value { get; set; }
}

internal class PriorityDict
{
    private readonly Dictionary<int, PriorityEntry> _entries = [];
    public IReadOnlyDictionary<int, PriorityEntry> Entries => _entries;

    public string Title { get; set; } = "";
    public string Annotation { get; set; } = "";
    public int ActionCount { get; set; } = 0;

    private static readonly List<string> DefaultName = ["MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4"];

    /// <summary>
    /// 索引器，直接读写对应Key的Value
    /// 若Key不存在则抛出异常
    /// </summary>
    public int this[int key]
    {
        get => Entries[key].Value;
        set => Entries[key].Value = value;
    }

    public void Init(string title, IReadOnlyList<string>? names = null, bool refreshActionCount = true)
    {
        // _pd.Init("八人机制");
        // _pd.Init("四人机制", ["T", "H", "D1", "D2"]);

        var resolvedNames = names ?? DefaultName;
        for (var i = _entries.Count - 1; i >= resolvedNames.Count; i--)
            _entries.Remove(i);

        for (var i = 0; i < resolvedNames.Count; i++)
        {
            if (!_entries.TryGetValue(i, out var entry))
            {
                entry = new PriorityEntry { Key = i };
                _entries.Add(i, entry);
            }
            entry.Name = resolvedNames[i];
            entry.Value = 0;
        }

        Title = title;
        Annotation = "";
        if (refreshActionCount)
            ActionCount = 0;
    }

    /// <summary>
    /// 为特定Key增加优先级
    /// </summary>
    /// <param name="key">key</param>
    /// <param name="priority">优先级数值</param>
    public void AddPriority(int key, int priority)
    {
        if (!Entries.TryGetValue(key, out var entry))
            throw new KeyNotFoundException($"Key {key} 不存在");
        entry.Value += priority;
    }

    /// <summary>
    /// 从 Entries 中找到前 <paramref name="count"/> 个数值最小的，得到新的列表返回，名次从 0 开始
    /// </summary>
    public List<PriorityEntry> SelectLowestEntries(int count)
        => SelectEntries(0, count);

    /// <summary>
    /// 从 Entries 中找到前 <paramref name="count"/> 个数值最大的，得到新的列表返回，名次从 0 开始
    /// </summary>
    public List<PriorityEntry> SelectHighestEntries(int count)
        => SelectEntries(0, count, true);

    private IOrderedEnumerable<PriorityEntry> Ordered(bool descending)
    {
        var entries = Entries.Values;

        return (descending
                ? entries.OrderByDescending(e => e.Value)
                : entries.OrderBy(e => e.Value))
            .ThenBy(e => e.Key);
    }

    /// <summary>
    /// 按指定排序方向对 Entries 排序后，跳过前 <paramref name="skip"/> 个条目，
    /// 再取接下来的 <paramref name="count"/> 个条目，返回新的列表。
    /// </summary>
    public List<PriorityEntry> SelectEntries(int skip, int count, bool descending = false)
        => Ordered(descending).Skip(skip).Take(count).ToList();

    /// <summary>
    /// 按指定排序方向对 Entries 排序后，获取指定名次的条目。
    /// </summary>
    public PriorityEntry GetEntryAtRank(int rank, bool descending = false)
        => Ordered(descending).ElementAt(rank);

    /// <summary>
    /// 按指定排序方向对 Entries 排序后，获取指定 key 对应的名次（从 0 开始）。
    /// </summary>
    public int GetRankOfKey(int key, bool descending = false)
    {
        if (!Entries.ContainsKey(key))
            throw new ArgumentOutOfRangeException(nameof(key));

        return Ordered(descending).ToList()
            .FindIndex(entry => entry.Key == key);
    }

    /// <summary>
    /// 一次性增加优先级数值
    /// 通常适用于特殊优先级（如H-T-D-H）
    /// </summary>
    public void AddPriorities(List<int> priorities)
    {
        if (Entries.Count != priorities.Count)
            throw new ArgumentException("输入的列表与内部设置长度不同");

        for (var i = 0; i < Entries.Count; i++)
            AddPriority(i, priorities[i]);
    }

    /// <summary>
    /// 输出优先级字典的Key与优先级
    /// </summary>
    public string ShowPriorities(bool showName = true)
    {
        var str = $"{Title} ({ActionCount}-th) 优先级字典：\n";
        if (!string.IsNullOrEmpty(Annotation))
            str += $"{Annotation}\n";
        if (Entries.Count == 0)
        {
            str += $"PriorityDict Empty.\n";
            return str;
        }
        foreach (var entry in Entries.Values)
        {
            str += $"Key {entry.Key} {(showName ? $"({entry.Name})" : "")}, Value {entry.Value}\n";
        }

        return str;
    }

    public void AddActionCount(int count = 1)
    {
        ActionCount += count;
    }

    public string ShowGroup(string name, List<PriorityEntry> entryList)
    {
        return $"{name}：{string.Join(" ", entryList.Select(x => $"({x.Name}, {x.Value})"))}";
    }
}

#endregion 优先级字典 类

#region 函数集
internal static class EventExtensions
{

    private static bool ParseHexId(string? idStr, out uint id)
    {
        id = 0;
        if (string.IsNullOrEmpty(idStr)) return false;
        try
        {
            var idStr2 = idStr.Replace("0x", "");
            id = uint.Parse(idStr2, System.Globalization.NumberStyles.HexNumber);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static bool TryParseVfxHandle(this Event ev, out nint handleId)
    {
        handleId = 0;
        var rawHandle = ev["Handle"];
        if (string.IsNullOrWhiteSpace(rawHandle))
            return false;

        var handleText = rawHandle.Trim();
        if (handleText.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            handleText = handleText[2..];

        return nint.TryParse(handleText, System.Globalization.NumberStyles.HexNumber, null, out handleId);
    }

    public static uint Id0(this Event ev)
    {
        return ParseHexId(ev["Id"], out var id) ? id : 0;
    }

    public static uint Index(this Event ev)
    {
        return JsonConvert.DeserializeObject<uint>(ev["Index"]);
    }

    public static uint DurationMilliseconds(this Event ev)
    {
        return JsonConvert.DeserializeObject<uint>(ev["DurationMilliseconds"]);
    }

    public static uint DataId(this Event ev)
    {
        return JsonConvert.DeserializeObject<uint>(ev["DataId"]);
    }
    
    public static uint SourceDataId(this Event @event)
    {
        return JsonConvert.DeserializeObject<uint>(@event["SourceDataId"]);
    }
}

internal static class IbcHelper
{
    public static IGameObject? GetById(this ScriptAccessory sa, ulong gameObjectId)
    {
        return sa.Data.Objects.SearchById(gameObjectId);
    }
    
    public static IGameObject? GetMe(this ScriptAccessory sa)
    {
        return sa.Data.Objects.LocalPlayer;
    }

    public static IEnumerable<IGameObject?> GetByDataId(this ScriptAccessory sa, uint dataId)
    {
        return sa.Data.Objects.Where(x => x.DataId == dataId);
    }

    public static string GetPlayerJob(this ScriptAccessory sa, IPlayerCharacter? playerObject, bool fullName = false)
    {
        if (playerObject == null) return "None";
        return fullName ? playerObject.ClassJob.Value.Name.ToString() : playerObject.ClassJob.Value.Abbreviation.ToString();
    }

    public static float GetStatusRemainingTime(this ScriptAccessory sa, IBattleChara? battleChara, uint statusId)
    {
        if (battleChara == null || !battleChara.IsValid()) return 0;
        unsafe
        {
            BattleChara* charaStruct = (BattleChara*)battleChara.Address;
            var statusIdx = charaStruct->GetStatusManager()->GetStatusIndex(statusId);
            return charaStruct->GetStatusManager()->GetRemainingTime(statusIdx);
        }
    }
    
    public static ushort GetStatusStackCount(this ScriptAccessory sa, IBattleChara? battleChara, uint statusId)
    {
        if (battleChara == null || !battleChara.IsValid()) return 0;
        unsafe
        {
            BattleChara* charaStruct = (BattleChara*)battleChara.Address;
            var statusIdx = charaStruct->GetStatusManager()->GetStatusIndex(statusId);
            if (statusIdx < 0) return 0;
            return charaStruct->StatusManager.Status[statusIdx].Param;
        }
    }
    
    public static List<ulong> GetTetherSource(this ScriptAccessory sa, IBattleChara? battleChara, uint tetherId)
    {
        List<ulong> tetherSourceId = [];
        if (battleChara == null || !battleChara.IsValid()) return [];
        unsafe
        {
            BattleChara* chara = (BattleChara*)battleChara.Address;
            var tetherList = chara->Vfx.Tethers;

            foreach (var tether in tetherList)
            {
                if (tether.Id != tetherId) continue;
                tetherSourceId.Add(tether.TargetId.ObjectId);
            }
        }
        return tetherSourceId;
    }
    
    public static unsafe byte? GetTransformationId(this ScriptAccessory sa, IGameObject? obj)
    {
        if (obj == null) return null;
        Character* objStruct = (Character*)obj.Address;
        return objStruct->Timeline.ModelState;
    }
}
#region 计算函数

internal static class MathTools
{
    public static float DegToRad(this float deg) => (deg + 360f) % 360f / 180f * float.Pi;
    public static float RadToDeg(this float rad) => (rad + 2 * float.Pi) % (2 * float.Pi) / float.Pi * 180f;
    
    /// <summary>
    /// 获得任意点与中心点的弧度值，以(0, 0, 1)方向为0，以(1, 0, 0)方向为pi/2。
    /// 即，逆时针方向增加。
    /// </summary>
    /// <param name="point">任意点</param>
    /// <param name="center">中心点</param>
    /// <returns></returns>
    public static float GetRadian(this Vector3 point, Vector3 center)
        => MathF.Atan2(point.X - center.X, point.Z - center.Z);

    /// <summary>
    /// 获得任意点与中心点的长度。
    /// </summary>
    /// <param name="point">任意点</param>
    /// <param name="center">中心点</param>
    /// <returns></returns>
    public static float GetLength(this Vector3 point, Vector3 center)
        => new Vector2(point.X - center.X, point.Z - center.Z).Length();
    
    public static string ToStr(this Vector3 point, int digits = 2)
        => $"({point.X.ToString($"F{digits}")}, {point.Y.ToString($"F{digits}")}, {point.Z.ToString($"F{digits}")})";

    /// <summary>
    /// 将任意点以中心点为圆心，逆时针旋转并延长。
    /// </summary>
    /// <param name="point">任意点</param>
    /// <param name="center">中心点</param>
    /// <param name="radian">旋转弧度</param>
    /// <param name="length">基于该点延伸长度</param>
    /// <returns></returns>
    public static Vector3 RotateAndExtend(this Vector3 point, Vector3 center, float radian, float length = 0)
    {
        var baseRad = point.GetRadian(center);
        var baseLength = point.GetLength(center);
        var rotRad = baseRad + radian;
        return new Vector3(
            center.X + MathF.Sin(rotRad) * (length + baseLength),
            center.Y,
            center.Z + MathF.Cos(rotRad) * (length + baseLength)
        );
    }
    
    /// <summary>
    /// 获得某角度所在划分区域
    /// </summary>
    /// <param name="radian">输入弧度</param>
    /// <param name="regionNum">区域划分数量</param>
    /// <param name="baseRegionIdx">0度所在区域的初始Idx</param>>
    /// <param name="isDiagDiv">是否为斜分割，默认为false</param>
    /// <param name="isCw">是否顺时针增加，默认为false</param>
    /// <returns></returns>
    public static int RadianToRegion(this float radian, int regionNum, int baseRegionIdx = 0, bool isDiagDiv = false, bool isCw = false)
    {
        var sepRad = float.Pi * 2 / regionNum;
        var inputAngle = radian * (isCw ? -1 : 1) + (isDiagDiv ? sepRad / 2 : 0);
        var rad = (inputAngle + 4 * float.Pi) % (2 * float.Pi);
        return ((int)Math.Floor(rad / sepRad) + baseRegionIdx + regionNum) % regionNum;
    }
    
    /// <summary>
    /// 将输入点左右折叠
    /// </summary>
    /// <param name="point">待折叠点</param>
    /// <param name="centerX">中心折线坐标点</param>
    /// <returns></returns>
    public static Vector3 FoldPointHorizon(this Vector3 point, float centerX)
        => point with { X = 2 * centerX - point.X };

    /// <summary>
    /// 将输入点上下折叠
    /// </summary>
    /// <param name="point">待折叠点</param>
    /// <param name="centerZ">中心折线坐标点</param>
    /// <returns></returns>
    public static Vector3 FoldPointVertical(this Vector3 point, float centerZ)
        => point with { Z = 2 * centerZ - point.Z };

    /// <summary>
    /// 将输入点中心对称
    /// </summary>
    /// <param name="point">输入点</param>
    /// <param name="center">中心点</param>
    /// <returns></returns>
    public static Vector3 PointCenterSymmetry(this Vector3 point, Vector3 center) 
        => point.RotateAndExtend(center, float.Pi, 0);
    
    /// <summary>
    /// 获取给定整数的指定位数
    /// </summary>
    /// <param name="val">给定数值</param>
    /// <param name="x">对应位数，个位为0</param>
    /// <returns>返回指定位的数字，如果x超出范围返回0</returns>
    public static int GetDecimalDigit(this int val, int x)
        => (int)(Math.Abs(val) / Math.Pow(10, x) % 10);
    
    /// <summary>
    /// 获取整数的指定二进制位值
    /// </summary>
    /// <param name="val">给定数值</param>
    /// <param name="bitPosition">二进制位位置，从最低位开始，最低位为0</param>
    /// <returns>返回指定位的值：0 或 1</returns>
    public static int GetBinaryBit(this int val, int bitPosition)
        => (val >> bitPosition) & 1;

    /// <summary>
    /// 获得两个弧度的差值，以 radReference 为 0，逆时针增加大于 0
    /// </summary>
    /// <param name="rad">取值角度</param>
    /// <param name="radReference">参考角度</param>
    /// <returns></returns>
    public static float GetDiffRad(this float rad, float radReference)
    {
        var diff = (rad - radReference + 4 * float.Pi) % (2 * float.Pi);
        if (diff > float.Pi) diff -= 2 * float.Pi;
        return diff;
    }
}

#endregion 计算函数

#region 位置序列函数
internal static class IndexHelper
{
    /// <summary>
    /// 输入玩家dataId，获得对应的位置index
    /// </summary>
    /// <param name="pid">玩家SourceId</param>
    /// <param name="sa"></param>
    /// <returns>该玩家对应的位置index</returns>
    public static int GetPlayerIdIndex(this ScriptAccessory sa, ulong pid)
    {
        // 获得玩家 IDX
        return sa.Data.PartyList.IndexOf((uint)pid);
    }

    /// <summary>
    /// 获得主视角玩家对应的位置index
    /// </summary>
    /// <param name="sa"></param>
    /// <returns>主视角玩家对应的位置index</returns>
    public static int GetMyIndex(this ScriptAccessory sa)
    {
        return sa.Data.PartyList.IndexOf(sa.Data.Me);
    }

    /// <summary>
    /// 输入玩家dataId，获得对应的位置称呼，输出字符仅作文字输出用
    /// </summary>
    /// <param name="pid">玩家SourceId</param>
    /// <param name="sa"></param>
    /// <returns>该玩家对应的位置称呼</returns>
    public static string GetPlayerJobById(this ScriptAccessory sa, uint pid)
    {
        // 获得玩家职能简称，无用处，仅作DEBUG输出
        var idx = sa.Data.PartyList.IndexOf(pid);
        var str = sa.GetPlayerJobByIndex(idx);
        return str;
    }

    /// <summary>
    /// 输入位置index，获得对应的位置称呼，输出字符仅作文字输出用
    /// </summary>
    /// <param name="idx">位置index</param>
    /// <param name="fourPeople">是否为四人迷宫</param>
    /// <param name="sa"></param>
    /// <returns></returns>
    public static string GetPlayerJobByIndex(this ScriptAccessory sa, int idx, bool fourPeople = false)
    {
        List<string> role8 = ["MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4"];
        List<string> role4 = ["T", "H", "D1", "D2"];
        if (idx < 0 || idx >= 8 || (fourPeople && idx >= 4))
            return "Unknown";
        return fourPeople ? role4[idx] : role8[idx];
    }
}
#endregion 位置序列函数

#region 绘图函数

internal static class DrawTools
{
    private static CancellationTokenSource _lifecycleCts = new();

    public static void ResetLifecycle()
    {
        _lifecycleCts.Cancel();
        _lifecycleCts.Dispose();
        _lifecycleCts = new CancellationTokenSource();
    }
    
    public static async void TextInfo(this ScriptAccessory sa, string msg,
        int delayMs = 0, int destroyMs = 3000, bool isWarning = false)
    {
        var token = _lifecycleCts.Token;
        try
        {
            await Task.Delay(delayMs, token);
            sa.Method.TextInfo(msg, destroyMs, isWarning);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public static async void TTS(this ScriptAccessory sa, string msg,
        int delayMs = 0, int voiceSpeed = 3)
    {
        var token = _lifecycleCts.Token;
        try
        {
            await Task.Delay(delayMs, token);
            sa.Method.TTS(msg, voiceSpeed);
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>
    /// 返回绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="ownerObj">绘图基准，可为UID或位置</param>
    /// <param name="targetObj">绘图指向目标，可为UID或位置</param>
    /// <param name="delay">延时delay ms出现</param>
    /// <param name="destroy">绘图自出现起，经destroy ms消失</param>
    /// <param name="name">绘图名称</param>
    /// <param name="radian">绘制图形弧度范围</param>
    /// <param name="rotation">绘制图形旋转弧度，以owner面前为基准，逆时针增加</param>
    /// <param name="width">绘制图形宽度，部分图形可保持与长度一致</param>
    /// <param name="length">绘制图形长度，部分图形可保持与宽度一致</param>
    /// <param name="innerWidth">绘制图形内宽，部分图形可保持与长度一致</param>
    /// <param name="innerLength">绘制图形内长，部分图形可保持与宽度一致</param>
    /// <param name="drawModeEnum">绘图方式</param>
    /// <param name="drawTypeEnum">绘图类型</param>
    /// <param name="color">使用颜色</param>
    /// <param name="byTime">动画效果随时间填充</param>
    /// <param name="byY">动画效果随距离变更</param>
    /// <param name="draw">是否直接绘图</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawOwnerBase(this ScriptAccessory sa, 
        object ownerObj, object targetObj, int delay, int destroy, string name, 
        float radian, float rotation, float width, float length, float innerWidth, float innerLength,
        DrawModeEnum drawModeEnum, DrawTypeEnum drawTypeEnum, Vector4 color,
        bool byTime = false, bool byY = false, bool draw = true, DrawCallbackDelegate? update = null)
        => DrawShape(sa, ownerObj, delay, destroy, name, drawTypeEnum, color, draw, update,
            drawModeEnum, targetObj, new(width, length), new(innerWidth, innerLength), radian, rotation, byTime, byY);

    private static DrawPropertiesEdit DrawShape(ScriptAccessory sa, object ownerObj,
        int delay, int destroy, string name, DrawTypeEnum type, Vector4 color, bool draw,
        DrawCallbackDelegate? update, DrawModeEnum mode, object? targetObj = null,
        Vector2 scale = default, Vector2 innerScale = default, float radian = 0, float rotation = 0,
        bool byTime = false, bool byY = false)
    {
        var dp = CreateDrawProperties(sa, ownerObj, delay, destroy, name, color);
        dp.Scale = scale;
        dp.InnerScale = innerScale;
        dp.Radian = radian;
        dp.Rotation = rotation;
        dp.ScaleMode |= byTime ? ScaleMode.ByTime : ScaleMode.None;
        dp.ScaleMode |= byY ? ScaleMode.YByDistance : ScaleMode.None;
        
        if (targetObj != null) SetDrawTarget(dp, targetObj);
        return SendIfRequested(sa, mode, type, dp, draw, update);
    }

    private static void SetDrawTarget(DrawPropertiesEdit dp, object targetObj)
    {
        switch (targetObj)
        {
            case 0:
            case 0u:
                break;
            case uint u:
                dp.TargetObject = u;
                break;
            case ulong ul:
                dp.TargetObject = ul;
                break;
            case Vector3 tpos:
                dp.TargetPosition = tpos;
                break;
            default:
                throw new ArgumentException($"targetObj {targetObj} 的目标类型 {targetObj.GetType()} 输入错误");
        }
        
    }

    private static DrawPropertiesEdit CreateDrawProperties(ScriptAccessory sa, object ownerObj,
        int delay, int destroy, string name, Vector4 color)
    {
        var dp = sa.Data.GetDefaultDrawProperties();
        dp.Name = name;
        dp.Color = color;
        dp.Delay = delay;
        dp.DestoryAt = destroy;
        switch (ownerObj)
        {
            case uint u:
                dp.Owner = u;
                break;
            case ulong ul:
                dp.Owner = ul;
                break;
            case Vector3 spos:
                dp.Position = spos;
                break;
            default:
                throw new ArgumentException($"ownerObj {ownerObj} 的目标类型 {ownerObj.GetType()} 输入错误");
        }
        return dp;
    }

    private static DrawPropertiesEdit SendIfRequested(ScriptAccessory sa, DrawModeEnum mode,
        DrawTypeEnum type, DrawPropertiesEdit dp, bool draw, DrawCallbackDelegate? update)
    {
        if (!draw) return dp;
        if (update == null)
            sa.Method.SendDraw(mode, type, dp);
        else
            sa.Method.SendDraw(mode, type, dp, update);
        return dp;
    }

    /// <summary>
    /// 返回指路绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="ownerObj">出发点</param>
    /// <param name="targetObj">结束点</param>
    /// <param name="delay">延时</param>
    /// <param name="destroy">消失时间</param>
    /// <param name="name">绘图名字</param>
    /// <param name="rotation">箭头旋转角度</param>
    /// <param name="width">箭头宽度</param>
    /// <param name="color">使用颜色</param>
    /// <param name="draw">是否直接绘制</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawGuidance(this ScriptAccessory sa,
        object ownerObj, object targetObj, int delay, int destroy, string name,
        Vector4 color, float rotation = 0, float width = 1f, bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Imgui, DrawCallbackDelegate? update = null)
        => DrawShape(sa, ownerObj, delay, destroy, name, DrawTypeEnum.Displacement, color, draw, update,
            drawMode, targetObj, new(width), rotation: rotation, byY: true);
    
    public static DrawPropertiesEdit DrawGuidance(this ScriptAccessory sa,
        object targetObj, int delay, int destroy, string name, Vector4 color, float rotation = 0, float width = 1f,
        bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Imgui, DrawCallbackDelegate? update = null)
        => sa.DrawGuidance((ulong)sa.Data.Me, targetObj, delay, destroy, name, color, rotation, width, draw, drawMode, update);

    /// <summary>
    /// 返回圆形绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="ownerObj">圆心</param>
    /// <param name="delay">延时</param>
    /// <param name="destroy">消失时间</param>
    /// <param name="name">绘图名字</param>
    /// <param name="scale">圆形径长</param>
    /// <param name="byTime">是否随时间扩充</param>
    /// <param name="color">使用颜色</param>
    /// <param name="draw">是否直接绘制</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawCircle(this ScriptAccessory sa,
        object ownerObj, int delay, int destroy, string name,
        float scale, Vector4 color, bool byTime = false, bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Default, DrawCallbackDelegate? update = null)
        => DrawShape(sa, ownerObj, delay, destroy, name, DrawTypeEnum.Circle, color, draw, update,
            drawMode, scale: new(scale), radian: float.Tau, byTime: byTime);

    /// <summary>
    /// 返回环形绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="ownerObj">圆心</param>
    /// <param name="delay">延时</param>
    /// <param name="destroy">消失时间</param>
    /// <param name="name">绘图名字</param>
    /// <param name="outScale">外径</param>
    /// <param name="innerScale">内径</param>
    /// <param name="byTime">是否随时间扩充</param>
    /// <param name="color">使用颜色</param>
    /// <param name="draw">是否直接绘制</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawDonut(this ScriptAccessory sa,
        object ownerObj, int delay, int destroy, string name,
        float outScale, float innerScale, Vector4 color, bool byTime = false, bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Default, DrawCallbackDelegate? update = null)
        => DrawShape(sa, ownerObj, delay, destroy, name, DrawTypeEnum.Donut, color, draw, update,
            drawMode, scale: new(outScale), innerScale: new(innerScale), radian: float.Tau, byTime: byTime);
    
    /// <summary>
    /// 返回扇形绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="ownerObj">圆心</param>
    /// <param name="targetObj">目标</param>
    /// <param name="delay">延时</param>
    /// <param name="destroy">消失时间</param>
    /// <param name="name">绘图名字</param>
    /// <param name="radian">弧度</param>
    /// <param name="rotation">旋转角度</param>
    /// <param name="outScale">外径</param>
    /// <param name="innerScale">内径</param>
    /// <param name="byTime">是否随时间扩充</param>
    /// <param name="color">使用颜色</param>
    /// <param name="draw">是否直接绘制</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawFan(this ScriptAccessory sa,
        object ownerObj, object targetObj, int delay, int destroy, string name, float radian, float rotation,
        float outScale, float innerScale, Vector4 color, bool byTime = false, bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Default, DrawCallbackDelegate? update = null)
        => DrawShape(sa, ownerObj, delay, destroy, name, innerScale == 0 ? DrawTypeEnum.Fan : DrawTypeEnum.Donut,
            color, draw, update, drawMode, targetObj, new(outScale), new(innerScale), radian, rotation, byTime);

    public static DrawPropertiesEdit DrawFan(this ScriptAccessory sa,
        object ownerObj, object targetObj, int delay, int destroy, string name, float radian, float rotation,
        float outScale, Vector4 color, bool byTime = false, bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Default,
        DrawCallbackDelegate? update = null)
        => sa.DrawFan(ownerObj, targetObj, delay, destroy, name, radian, rotation, outScale, 0,
            color, byTime, draw, drawMode, update);

    public static DrawPropertiesEdit DrawFan(this ScriptAccessory sa,
        object ownerObj, int delay, int destroy, string name, float radian, float rotation,
        float outScale, Vector4 color, bool byTime = false, bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Default,
        DrawCallbackDelegate? update = null)
        => sa.DrawFan(ownerObj, 0, delay, destroy, name, radian, rotation, outScale, 0,
            color, byTime, draw, drawMode, update);

    public static DrawPropertiesEdit DrawFan(this ScriptAccessory sa,
        object ownerObj, int delay, int destroy, string name, float radian, float rotation,
        float outScale, float innerScale, Vector4 color, bool byTime = false, bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Default, DrawCallbackDelegate? update = null)
        => sa.DrawFan(ownerObj, 0, delay, destroy, name, radian, rotation, outScale, innerScale, 
            color, byTime, draw, drawMode, update);

    /// <summary>
    /// 返回矩形绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="ownerObj">矩形起始</param>
    /// <param name="targetObj">目标</param>
    /// <param name="delay">延时</param>
    /// <param name="destroy">消失时间</param>
    /// <param name="name">绘图名字</param>
    /// <param name="rotation">旋转角度</param>
    /// <param name="width">矩形宽度</param>
    /// <param name="length">矩形长度</param>
    /// <param name="byTime">是否随时间扩充</param>
    /// <param name="byY">是否随距离扩充</param>
    /// <param name="color">使用颜色</param>
    /// <param name="draw">是否直接绘制</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawRect(this ScriptAccessory sa,
        object ownerObj, object targetObj, int delay, int destroy, string name, float rotation,
        float width, float length, Vector4 color, bool byTime = false, bool byY = false, 
        bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Default, DrawCallbackDelegate? update = null)
        => DrawShape(sa, ownerObj, delay, destroy, name, DrawTypeEnum.Rect, color, draw, update,
            drawMode, targetObj, new(width, length), rotation: rotation, byTime: byTime, byY: byY);
    
    public static DrawPropertiesEdit DrawRect(this ScriptAccessory sa,
        object ownerObj, int delay, int destroy, string name, float rotation,
        float width, float length, Vector4 color, bool byTime = false, bool byY = false, 
        bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Default, DrawCallbackDelegate? update = null)
        => sa.DrawRect(ownerObj, 0, delay, destroy, name, rotation, width, length, color, byTime, byY, draw, drawMode, update);
    
    /// <summary>
    /// 返回背对绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="targetObj">目标</param>
    /// <param name="delay">延时</param>
    /// <param name="destroy">消失时间</param>
    /// <param name="name">绘图名字</param>
    /// <param name="color">使用颜色</param>
    /// <param name="draw">是否直接绘制</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawSightAvoid(this ScriptAccessory sa,
        object targetObj, int delay, int destroy, string name, Vector4 color, bool draw = true, DrawCallbackDelegate? update = null, DrawModeEnum drawMode = DrawModeEnum.Default)
        => DrawShape(sa, sa.Data.Me, delay, destroy, name, DrawTypeEnum.SightAvoid, color, draw, update,
            drawMode, targetObj);

    /// <summary>
    /// 返回击退绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="targetObj">击退源</param>
    /// <param name="delay">延时</param>
    /// <param name="destroy">消失时间</param>
    /// <param name="name">绘图名字</param>
    /// <param name="width">箭头宽</param>
    /// <param name="length">箭头长</param>
    /// <param name="color">使用颜色</param>
    /// <param name="draw">是否直接绘制</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawKnockBack(this ScriptAccessory sa,
        object targetObj, int delay, int destroy, string name, float width, float length,
        Vector4 color, bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Default, DrawCallbackDelegate? update = null)
        => DrawShape(sa, sa.Data.Me, delay, destroy, name, DrawTypeEnum.Displacement, color, draw, update,
            drawMode, targetObj, new(width, length), rotation: float.Pi);

    /// <summary>
    /// 返回线型绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="ownerObj">线条起始</param>
    /// <param name="targetObj">线条目标</param>
    /// <param name="delay">延时</param>
    /// <param name="destroy">消失时间</param>
    /// <param name="name">绘图名字</param>
    /// <param name="rotation">旋转角度</param>
    /// <param name="width">线条宽度</param>
    /// <param name="length">线条长度</param>
    /// <param name="byTime">是否随时间扩充</param>
    /// <param name="byY">是否随距离扩充</param>
    /// <param name="color">使用颜色</param>
    /// <param name="draw">是否直接绘制</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawLine(this ScriptAccessory sa,
        object ownerObj, object targetObj, int delay, int destroy, string name, float rotation,
        float width, float length, Vector4 color, bool byTime = false, bool byY = false, 
        bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Vfx, DrawCallbackDelegate? update = null)
        => DrawShape(sa, ownerObj, delay, destroy, name, DrawTypeEnum.Line, color, draw, update,
            drawMode, targetObj, new(width, length), radian: 1, rotation: rotation, byTime: byTime, byY: byY);

    /// <summary>
    /// 返回箭头绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="ownerObj">箭头起始</param>
    /// <param name="targetObj">箭头目标</param>
    /// <param name="delay">延时</param>
    /// <param name="destroy">消失时间</param>
    /// <param name="name">绘图名字</param>
    /// <param name="rotation">旋转角度</param>
    /// <param name="width">箭头宽度</param>
    /// <param name="length">箭头长度</param>
    /// <param name="byTime">是否随时间扩充</param>
    /// <param name="byY">是否随距离扩充</param>
    /// <param name="color">使用颜色</param>
    /// <param name="draw">是否直接绘制</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawArrow(this ScriptAccessory sa,
        object ownerObj, object targetObj, int delay, int destroy, string name, float rotation,
        float width, float length, Vector4 color, 
        bool byTime = false, bool byY = false, bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Imgui, DrawCallbackDelegate? update = null)
        => DrawShape(sa, ownerObj, delay, destroy, name, DrawTypeEnum.Arrow, color, draw, update,
            drawMode, targetObj, new(width, length), radian: 1, rotation: rotation, byTime: byTime, byY: byY);

    /// <summary>
    /// 返回两对象间连线绘图
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="ownerObj">起始源</param>
    /// <param name="targetObj">目标源</param>
    /// <param name="delay">延时</param>
    /// <param name="destroy">消失时间</param>
    /// <param name="name">绘图名字</param>
    /// <param name="width">线宽</param>
    /// <param name="color">使用颜色</param>
    /// <param name="draw">是否直接绘制</param>
    /// <returns></returns>
    public static DrawPropertiesEdit DrawConnection(this ScriptAccessory sa, object ownerObj, object targetObj,
        int delay, int destroy, string name, Vector4 color, float width = 1f, bool draw = true, DrawModeEnum drawMode = DrawModeEnum.Imgui, DrawCallbackDelegate? update = null)
        => DrawShape(sa, ownerObj, delay, destroy, name, DrawTypeEnum.Line, color, draw, update,
            drawMode, targetObj, new(width), byY: true);

    public static DrawPropertiesEdit DrawText(this ScriptAccessory sa, object ownerObj,
        int delay, int destroy, string name, Vector4 color, string text, TextPlacement tp, 
        float fontSize = 1f, bool draw = true, DrawCallbackDelegate? update = null, DrawModeEnum drawMode = DrawModeEnum.Dx11)
    {
        var dp = CreateDrawProperties(sa, ownerObj, delay, destroy, name, color);
        dp.Scale = new Vector2(fontSize);
        dp.Text = text;
        dp.TextPlacement = tp;
        dp.Decal = false;
        return SendIfRequested(sa, drawMode, DrawTypeEnum.Text, dp, draw, update);
    }

    public static DrawPropertiesEdit DrawPolygon(this ScriptAccessory sa, object ownerObj,
        int delay, int destroy, string name, List<Vector3[]> polygon, Vector4 color,
        PolygonSpace space = PolygonSpace.Local, bool draw = true, DrawCallbackDelegate? update = null, DrawModeEnum drawMode = DrawModeEnum.Dx11)
    {
        var dp = CreateDrawProperties(sa, ownerObj, delay, destroy, name, color);
        dp.PolygonSpace = space;
        dp.Polygon = polygon;
        return SendIfRequested(sa, drawMode, DrawTypeEnum.Polygon, dp, draw, update);
    }
    
    /// <summary>
    /// 赋予输入的dp以仇恨顺序绘图
    /// </summary>
    /// <param name="self"></param>
    /// <param name="setOwner">获得目标赋值给owner</param>
    /// <param name="orderIdx">仇恨顺序，从1开始</param>
    /// <returns></returns>
    public static DrawPropertiesEdit SetEnmityOrder(this DrawPropertiesEdit self, bool setOwner, uint orderIdx)
    {
        if (setOwner)
        {
            self.CentreResolvePattern = PositionResolvePatternEnum.OwnerEnmityOrder;
            self.CentreOrderIndex = orderIdx;
        }
        else
        {
            self.TargetResolvePattern = PositionResolvePatternEnum.OwnerEnmityOrder;
            self.TargetOrderIndex = orderIdx;
        }

        return self;
    }
    
    /// <summary>
    /// 赋予输入的dp以远近目标绘图
    /// </summary>
    /// <param name="self"></param>
    /// <param name="setOwner">获得目标赋值给owner</param>
    /// <param name="isNearOrder">从owner计算，近顺序或远顺序</param>
    /// <param name="orderIdx">从1开始</param>
    /// <returns></returns>
    public static DrawPropertiesEdit SetDistanceOrder(this DrawPropertiesEdit self, bool setOwner, 
        bool isNearOrder, uint orderIdx)
    {
        if (setOwner)
        {
            self.CentreResolvePattern = isNearOrder
                ? PositionResolvePatternEnum.PlayerNearestOrder
                : PositionResolvePatternEnum.PlayerFarestOrder;
            self.CentreOrderIndex = orderIdx;
        }
        else
        {
            self.TargetResolvePattern = isNearOrder
                ? PositionResolvePatternEnum.PlayerNearestOrder
                : PositionResolvePatternEnum.PlayerFarestOrder;
            self.TargetOrderIndex = orderIdx;
        }
        return self;
    }
    
    /// <summary>
    /// 赋予输入的dp以owner目标为源的绘图
    /// </summary>
    /// <param name="self"></param>
    /// <param name="setOwner">获得目标赋值给owner</param>
    /// <returns></returns>
    public static DrawPropertiesEdit SetOwnerTarget(this DrawPropertiesEdit self, bool setOwner)
    {
        if (setOwner)
            self.CentreResolvePattern = PositionResolvePatternEnum.OwnerTarget;
        else
            self.TargetResolvePattern = PositionResolvePatternEnum.OwnerTarget;
        return self;
    }
    
    /// <summary>
    /// 在指定位置添加Omen
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="position">生成位置</param>
    /// <param name="omenId">omenID</param>
    /// <param name="delayMs">延时</param>
    /// <param name="destroyMs">消失时间</param>
    /// <param name="omenScale">omen缩放倍数</param>
    /// <param name="color">omen颜色</param>
    /// <param name="rotation">omen旋转弧度</param>
    /// <param name="speed">播放速度</param>
    /// <returns></returns>
    public static void DrawOmen(this ScriptAccessory sa, Vector3 position, uint omenId,
        int delayMs, int destroyMs, Vector3 omenScale, Vector4? color = null, float rotation = 0f, float speed = 1f)
    {
        Task.Delay(Math.Max(50, delayMs)).ContinueWith(t =>
        {
            var handle = sa.Method.VfxMethod.CreateOmen(omenId, 
                omenScale, position, rotation,
                color ?? Vector4.One, destroyAt: destroyMs);
            sa.Method.RunOnMainThreadAsync(() =>
            {
                sa.Method.VfxMethod.SetVfxSpeed(handle, speed);
            });
        });
    }
    
    /// <summary>
    /// 在实体上添加Lockon
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="objectId">实体</param>
    /// <param name="lockonId">头标ID</param>
    /// <param name="delayMs">延时</param>
    /// <param name="destroyMs">消失时间</param>
    /// <param name="iconScale">头标缩放倍数</param>
    /// <param name="speed">播放速度</param>
    /// <returns></returns>
    public static void DrawLockOn(this ScriptAccessory sa, ulong objectId, uint lockonId,
        int delayMs, int destroyMs, float iconScale = 2f, float speed = 1)
    {
        Task.Delay(Math.Max(50, delayMs)).ContinueWith(t =>
        {
            var handle = sa.Method.VfxMethod.CreateLockOn(lockonId, objectId, Vector4.One, destroyAt: destroyMs,
                (ref Vector4 color, ref Vector4 pos, ref Vector3 scale) =>
                {
                    scale = new Vector3(iconScale, iconScale, iconScale);
                });
            sa.Method.RunOnMainThreadAsync(() =>
            {
                sa.Method.VfxMethod.SetVfxSpeed(handle, speed);
            });
        });        
    }

    /// <summary>
    /// 在指定位置添加Lockon
    /// </summary>
    /// <param name="sa"></param>
    /// <param name="position">生成位置</param>
    /// <param name="lockonId">头标ID</param>
    /// <param name="delayMs">延时</param>
    /// <param name="destroyMs">消失时间</param>
    /// <param name="objIdBias">生成虚拟实体ID偏置</param>
    /// <param name="iconScale">头标缩放倍数</param>
    /// <param name="speed">播放速度</param>
    /// <returns></returns>
    public static void DrawLockOn(this ScriptAccessory sa, Vector3 position, uint lockonId,
        int delayMs, int destroyMs, uint objIdBias = 0, float iconScale = 2f, float speed = 1)
    {
        var virtualObjectId = 0x40001234u + objIdBias;
        var objHandle = sa.Method.ObjectMethod.CreateEmptyChara(virtualObjectId);

        Task.Delay(Math.Max(50, delayMs)).ContinueWith(t =>
        {
            var handle = sa.Method.VfxMethod.CreateLockOn(lockonId, virtualObjectId, Vector4.One, destroyAt: destroyMs,
                (ref Vector4 color, ref Vector4 pos, ref Vector3 scale) =>
                {
                    scale = new Vector3(iconScale, iconScale, iconScale);
                    unsafe
                    {
                        var obj = (BattleChara*)objHandle;
                        obj->Position = position;
                    }
                });
            sa.Method.RunOnMainThreadAsync(() =>
            {
                sa.Method.VfxMethod.SetVfxSpeed(handle, speed);
            });
            Task.Delay(destroyMs).ContinueWith(t =>
            {
                if (sa.GetById(virtualObjectId) is not { } obj) return;
                sa.Method.ObjectMethod.DestoryChara(objHandle);
            });
        });
    }

    public static void DrawCountDown(this ScriptAccessory sa, ulong objectId, 
        int delayMs, float iconScale = 2f, float speed = 1)
        => sa.DrawLockOn(objectId, 184, delayMs, (int)(6000f / speed), iconScale, speed);

    public static void DrawCountDown(this ScriptAccessory sa, Vector3 position, 
        int delayMs,  uint objIdBias = 0, float iconScale = 2f, float speed = 1)
        => sa.DrawLockOn(position, 184, delayMs, (int)(6000f / speed), objIdBias, iconScale, speed);
    
    public static void DrawLaser(this ScriptAccessory sa, Vector3 position, 
        int delayMs, int destroyMs, Vector3 omenScale, Vector4? color = null)
        => sa.DrawOmen(position, 358, delayMs, destroyMs, omenScale, color ?? Vector4.One);
}

#endregion 绘图函数

#region 标点函数

internal static class MarkerHelper
{
    private static string GetMarkerName(MarkType marker) => marker switch
    {
        MarkType.None => "无标记",
        MarkType.Attack1 => "攻击1",
        MarkType.Attack2 => "攻击2",
        MarkType.Attack3 => "攻击3",
        MarkType.Attack4 => "攻击4",
        MarkType.Attack5 => "攻击5",
        MarkType.Attack6 => "攻击6",
        MarkType.Attack7 => "攻击7",
        MarkType.Attack8 => "攻击8",
        MarkType.Bind1 => "锁链1",
        MarkType.Bind2 => "锁链2",
        MarkType.Bind3 => "锁链3",
        MarkType.Stop1 => "禁止1",
        MarkType.Stop2 => "禁止2",
        MarkType.Square => "方块",
        MarkType.Circle => "圆圈",
        MarkType.Cross => "叉号",
        MarkType.Triangle => "三角",
        _ => $"未知头标（{(int)marker}）"
    };

    public static void LocalMarkClear(this ScriptAccessory sa)
    {
        sa.DebugMsg($"删除本地标点。");
        sa.Method.Mark(0xE000000, MarkType.Attack1, true);
        sa.Method.Mark(0xE000000, MarkType.Attack2, true);
        sa.Method.Mark(0xE000000, MarkType.Attack3, true);
        sa.Method.Mark(0xE000000, MarkType.Attack4, true);
        sa.Method.Mark(0xE000000, MarkType.Attack5, true);
        sa.Method.Mark(0xE000000, MarkType.Attack6, true);
        sa.Method.Mark(0xE000000, MarkType.Attack7, true);
        sa.Method.Mark(0xE000000, MarkType.Attack8, true);
        sa.Method.Mark(0xE000000, MarkType.Bind1, true);
        sa.Method.Mark(0xE000000, MarkType.Bind2, true);
        sa.Method.Mark(0xE000000, MarkType.Bind3, true);
        sa.Method.Mark(0xE000000, MarkType.Stop1, true);
        sa.Method.Mark(0xE000000, MarkType.Stop2, true);
        sa.Method.Mark(0xE000000, MarkType.Square, true);
        sa.Method.Mark(0xE000000, MarkType.Circle, true);
        sa.Method.Mark(0xE000000, MarkType.Cross, true);
        sa.Method.Mark(0xE000000, MarkType.Triangle, true);
    }

    public static void MarkClear(this ScriptAccessory sa,
        bool enable = true, bool local = false, bool localString = false)
    {
        if (!enable) return;
        if (localString)
        {
            sa.DebugMsg("[指挥模拟] 清除所有头标");
            return;
        }

        sa.DebugMsg($"接收命令：删除标点");
        if (local)
            sa.LocalMarkClear();
        else
            sa.Method.MarkClear();
    }

    public static void MarkPlayerByIdx(this ScriptAccessory sa, int idx, MarkType marker,
        bool enable = true, bool local = false, bool localString = false)
    {
        if (!enable) return;
        if (localString)
        {
            var name = sa.GetById(sa.Data.PartyList[idx])?.Name.TextValue;
            sa.DebugMsg($"[指挥模拟] {sa.GetPlayerJobByIndex(idx)} {name} → {GetMarkerName(marker)}");
        }
        else
            sa.Method.Mark(sa.Data.PartyList[idx], marker, local);
    }

    public static void MarkPlayerById(this ScriptAccessory sa, uint id, MarkType marker,
        bool enable = true, bool local = false, bool localString = false)
    {
        if (!enable) return;
        if (localString)
            sa.DebugMsg($"[本地字符模拟] 为{sa.GetPlayerIdIndex(id)}({sa.GetPlayerJobById(id)})标上{marker}。");
        else
            sa.Method.Mark(id, marker, local);
    }

    public static int GetMarkedPlayerIndex(this ScriptAccessory sa, List<MarkType> markerList, MarkType marker)
    {
        return markerList.IndexOf(marker);
    }
}

#endregion

#region 调试函数

/// <summary>
/// 调试输出函数集，缓冲消息分批串行输出，每批按 order 升序、同值按接收顺序排列。
/// </summary>
internal static class DebugFunction
{
    private const bool EnableWhiteList = false;
    private const bool EnableBlackList = true;
    private const int FlushDelayMs = 200;
    private const int OutputIntervalMs = 20;

    private static readonly List<string> PrefixWhiteList = [""];
    private static readonly List<string> PrefixBlackList = [""];
    
    private static readonly List<(int Order, string Content, bool ShowInChatBox)> _buffer = new();
    private static bool _isProcessing;
    private static readonly object _lock = new();
    
    public static void DebugMsg(this ScriptAccessory sa, string msg,
        int order = 0, bool showInChatBox = true, bool immediate = false,
        [CallerMemberName] string prefix = "")
    {
        if (!UcobReborn.Debugging) return;
        
        if (EnableWhiteList && !PrefixWhiteList.Contains(prefix)) return;
        if (EnableBlackList && PrefixBlackList.Contains(prefix)) return;

        var content = $"[{prefix}] {msg}";

        if (immediate)
        {
            sa.Log.Debug(content);
            if (showInChatBox)
                sa.Method.SendChat($"/e {content}");
            return;
        }
        
        lock (_lock)
        {
            _buffer.Add((order, content, showInChatBox));
            if (_isProcessing) return;
            _isProcessing = true;
        }
        _ = ProcessQueueAsync(sa);
    }

    private static async Task ProcessQueueAsync(ScriptAccessory sa)
    {
        while (true)
        {
            await Task.Delay(FlushDelayMs);
            List<(int Order, string Content, bool ShowInChatBox)> batch;
            lock (_lock)
            {
                batch = _buffer.ToList();
                _buffer.Clear();
            }

            foreach (var entry in batch.OrderBy(x => x.Order))
            {
                try
                {
                    sa.Log.Debug(entry.Content);
                    if (entry.ShowInChatBox)
                        sa.Method.SendChat($"/e {entry.Content}");
                }
                catch (Exception ex)
                {
                    sa.Log.Error(ex.ToString());
                }
                await Task.Delay(OutputIntervalMs);
            }

            lock (_lock)
            {
                if (_buffer.Count > 0) continue;
                _isProcessing = false;
                return;
            }
        }
    }
}

#endregion 调试函数

#region 特殊函数

internal static class SpecialFunction
{
    public static void SetTargetable(this ScriptAccessory sa, IGameObject? obj, bool targetable)
    {
        if (obj == null || !obj.IsValid())
        {
            sa.Log.Error($"传入的IGameObject不合法。");
            return;
        }
        unsafe
        {
            GameObject* charaStruct = (GameObject*)obj.Address;
            if (targetable)
            {
                if (obj.IsDead || obj.IsTargetable) return;
                charaStruct->TargetableStatus |= ObjectTargetableFlags.IsTargetable;
            }
            else
            {
                if (!obj.IsTargetable) return;
                charaStruct->TargetableStatus &= ~ObjectTargetableFlags.IsTargetable;
            }
        }
        sa.DebugMsg($"SetTargetable {targetable} => {obj.Name} {obj}");
    }

    public static unsafe bool IsMoving(this ScriptAccessory sa)
    {
        FFXIVClientStructs.FFXIV.Client.UI.Agent.AgentMap* ptr = FFXIVClientStructs.FFXIV.Client.UI.Agent.AgentMap.Instance();
        return ptr is not null && ptr->IsPlayerMoving;
    }
    
    public static unsafe void ScaleModify(this ScriptAccessory sa, IGameObject? obj, float scale, bool vfxScaled = true)
    {
        sa.Method.RunOnMainThreadAsync(Action);
        void Action()
        {
            if (obj == null) return;
            GameObject* charaStruct = (GameObject*)obj.Address;
            if (!obj.IsValid() || !charaStruct->IsReadyToDraw())
            {
                sa.Log.Error($"传入的IGameObject不合法。");
                return;
            }
            charaStruct->Scale = scale;
            if (vfxScaled)
                charaStruct->VfxScale = scale;

            if (charaStruct->IsCharacter())
                ((BattleChara*)charaStruct)->Character.CharacterData.ModelScale = scale;
        
            charaStruct->DisableDraw();
            charaStruct->EnableDraw();
        
            sa.Log.Debug($"ScaleModify => {obj.Name.TextValue} | {obj} => {scale}");
        }
    }

    public static void SetRotation(this ScriptAccessory sa, IGameObject? obj, float radian, bool show = false)
    {
        if (obj == null || !obj.IsValid())
        {
            sa.Log.Error($"传入的IGameObject不合法。");
            return;
        }
        unsafe
        {
            GameObject* charaStruct = (GameObject*)obj.Address;
            charaStruct->SetRotation(radian);
        }
        sa.DebugMsg($"改变面向 {obj.Name.TextValue} | {obj.GameObjectId} => {radian.RadToDeg()}");
        
        if (!show) return;
        var ownerObj = sa.GetById(obj.GameObjectId);
        if (ownerObj == null) return;
        var dp = sa.DrawGuidance(obj.GameObjectId, 0, 0, 2000, $"改变面向 {obj.Name.TextValue}", sa.Data.DefaultSafeColor, radian, draw: false);
        dp.FixRotation = true;
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Arrow, dp);
    }

    public static void SetPosition(this ScriptAccessory sa, IGameObject? obj, Vector3 position, bool show = false)
    {
        if (obj == null || !obj.IsValid())
        {
            sa.Log.Error($"传入的IGameObject不合法。");
            return;
        }
        unsafe
        {
            GameObject* charaStruct = (GameObject*)obj.Address;
            charaStruct->SetPosition(position.X, position.Y, position.Z);
        }
        sa.Log.Debug($"改变位置 => {obj.Name.TextValue} | {obj.EntityId} => {position}");
        
        if (!show) return;
        var dp = sa.DrawCircle(position, 0, 2000, $"传送点 {obj.Name.TextValue}", 0.5f, sa.Data.DefaultSafeColor, draw: false);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Circle, dp);
    }
    
    private static unsafe void SetRenderFlags(VisibilityFlags* flagsPtr, VisibilityFlags value) => *flagsPtr = value;
    private static unsafe void SetRenderFlags(int* flagsPtr, VisibilityFlags value) => *flagsPtr = (int)value;

    public static unsafe void WriteVisible(this ScriptAccessory sa, IGameObject? actor, bool visible)
    {
        const VisibilityFlags VISIBLE_FLAG = VisibilityFlags.None;
        const VisibilityFlags INVISIBILITY_FLAG = VisibilityFlags.Model;
        try
        {
            var flagsPtr = &((GameObject*)actor?.Address)->RenderFlags;
            SetRenderFlags(flagsPtr, visible ? VISIBLE_FLAG : INVISIBILITY_FLAG);
        }
        catch (Exception e)
        {
            sa.Log.Error(e.ToString());
            throw;
        }
    }
    
    public static unsafe void AlphaModify(this ScriptAccessory sa, IGameObject? obj, float alpha,
        Func<float, bool>? shouldModify = null)
    {
        alpha = Math.Clamp(alpha, 0f, 1f);
        sa.Method.RunOnMainThreadAsync(Action);
        void Action()
        {
            if (obj == null) return;
            
            Character* charaStruct = (Character*)obj.Address;
            if (!obj.IsValid() || !charaStruct->IsReadyToDraw())
            {
                sa.Log.Error($"传入的IGameObject不合法。");
                return;
            }
            
            if (!charaStruct->IsCharacter())
            {
                sa.Log.Error($"传入的IGameObject不是Character，无法修改透明度。");
                return;
            }
            
            if (shouldModify != null && !shouldModify(charaStruct -> Alpha))
                return;

            charaStruct->Alpha = alpha;
            sa.DebugMsg($"AlphaModify => {obj.Name.TextValue} | {obj} => {alpha}");
        }
    }

    public static unsafe void Redraw(this ScriptAccessory sa, IGameObject? obj)
    {
        sa.Method.RunOnMainThreadAsync(Action);
        void Action()
        {
            if (obj == null) return;
            GameObject* charaStruct = (GameObject*)obj.Address;
            if (!obj.IsValid() || !charaStruct->IsReadyToDraw())
            {
                sa.Log.Error($"传入的IGameObject不合法。");
                return;
            }
            
            charaStruct->DisableDraw();
            charaStruct->EnableDraw();
        }
    }
}

#endregion 特殊函数

#endregion 函数集
