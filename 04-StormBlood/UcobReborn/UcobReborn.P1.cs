using System;
using KodakkuAssist.Module.GameEvent;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent.Struct;
using KodakkuAssist.Module.Draw;
using KodakkuAssist.Data;
using KodakkuAssist.Module.Draw.Manager;
using KodakkuAssist.Module.GameEvent.Types;
using KodakkuAssist.Extensions;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Numerics;
using Newtonsoft.Json;
using System.Linq;
using System.Globalization;
using System.Runtime.CompilerServices;
using Dalamud.Plugin.Services;
using Dalamud.Utility.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace UsamisKodakku.Scripts._04_StormBlood.UcobReborn;

public partial class UcobReborn
{
    private partial class RuntimeParams
    {
        public readonly P1StateParams P1 = new();
    }

    #region P1

    [ScriptMethod(name: "———————— 《P1》 ————————",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P1_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P1_记录双塔尼亚ID",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["TargetIndex:1"],
        userControl: Debugging)]
    public void P1_记录双塔尼亚ID(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 > 1999) return;
        if (_ucob.P1.双塔尼亚_ObjId != 0 &&
            sa.GetById(_ucob.P1.双塔尼亚_ObjId) is { DataId: 8159 } cached &&
            cached.IsValid())
        {
            return;
        }

        if (从事件获取双塔尼亚(ev, sa) is not { } boss) return;
        _ucob.P1.双塔尼亚_ObjId = boss.GameObjectId;
    }

    [ScriptMethod(name: "P1_双塔透明化且显示中心",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["TargetIndex:1"],
        userControl: true)]
    public void P1_双塔透明化且显示中心(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 > 1999) return;
        if (_ucob.P1.双塔中心已绘制ObjId != 0 &&
            sa.GetById(_ucob.P1.双塔中心已绘制ObjId) is { DataId: 8159 } cached &&
            cached.IsValid())
        {
            return;
        }

        if (从事件获取双塔尼亚(ev, sa) is not { } boss) return;
        lock (_stateLock)
        {
            if (_ucob.当前阶段 > 1999 || _ucob.P1.双塔中心已绘制ObjId == boss.GameObjectId) return;
            _ucob.P1.双塔尼亚_ObjId = boss.GameObjectId;
            _ucob.P1.双塔中心已绘制ObjId = boss.GameObjectId;
        }

        sa.AlphaModify(boss, 0.5f);
        sa.Method.RemoveDraw(@"P1_9999_双塔尼亚中心点.*");
        // 不能被转阶段的删除绘图删掉
        sa.DrawCircle(boss.GameObjectId, 0, Int32.MaxValue,
            $"P1_9999_双塔尼亚中心点_内圆", 0.4f, new Vector4(1, 0, 0, 2), drawMode: DrawModeEnum.Imgui);
        sa.DrawDonut(boss.GameObjectId, 0, Int32.MaxValue,
            $"P1_9999_双塔尼亚中心点_外环", 0.5f, 0.4f, new Vector4(0, 1, 1, 1), drawMode: DrawModeEnum.Imgui);
    }

    [ScriptMethod(name: "P1_循环技能判定",
        eventType: EventTypeEnum.ActionEffect, 
        eventCondition: ["ActionId:regex:^(989[678]|990[12])$", "TargetIndex:1"],
        userControl: Debugging)]
    public void P1_循环技能判定(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 > 1999) return;
        if (ev.ActionId == 9901)
        {
            // if (!await WaitUntilConditions([() => _ucob.P1.液体地狱循环轴判断次数 != _ucob.液体地狱判定次数])) return;
            _ucob.P1.液体地狱循环轴判断次数++;
            sa.DebugMsg($"液体地狱循环轴判断次数改变 {_ucob.P1.液体地狱循环轴判断次数}");
            if (_ucob.P1.液体地狱循环轴判断次数 < 5) return;
            _ucob.P1.液体地狱循环轴判断次数 = 0;
        }
        _ucob.P1.增加循环技能序号();
        sa.DebugMsg($"当前循环技能序号：{_ucob.P1.技能序号} 阶段 {_ucob.当前阶段}");
    }

    private async void 垂直下落绘图(ScriptAccessory sa)
    {
        if (_ucob.当前阶段 < 1999)
        {
            if (!await WaitUntilConditions(
                conditions:
                [
                    () => _ucob.P1.技能循环轴[_ucob.P1.技能序号] == TwinTaniaSkills.垂直下落,
                ])) return;
        }
        
        var obj = 查找并记录双塔尼亚(sa, requireTargetable: true) ?? 查找并记录双塔尼亚(sa, requireTargetable: false);
        if (obj == null) return;

        sa.TextInfo("即将垂直下落（顺劈）", destroyMs: 1500);
        sa.TTS("即将顺劈");

        var dp = sa.DrawFan(obj.GameObjectId, 0, 10000, $"GEN_{_ucob.当前阶段}_垂直下落范围", 90f.DegToRad(), 0, 11.96f, 0,
            sa.Data.DefaultDangerColor.WithW(1.5f), draw: false);
        dp.SetOwnerTarget(false);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Fan, dp);
    }
    
    [ScriptMethod(name: "P1_垂直下落范围（开场）",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["TargetIndex:1"],
        userControl: true)]
    public void P1_垂直下落范围开场(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 > 1999 || _ucob.P1.开场下压已触发 || ev.ActionId == P1StateParams.垂直下落) return;

        if (从事件获取双塔尼亚(ev, sa) is not { } boss) return;
        lock (_stateLock)
        {
            if (_ucob.当前阶段 > 1999 || _ucob.P1.开场下压已触发) return;
            _ucob.P1.开场下压已触发 = true;
            _ucob.P1.双塔尼亚_ObjId = boss.GameObjectId;
        }

        垂直下落绘图(sa);
    }

    [ScriptMethod(name: "P1_垂直下落范围（中段）",
        eventType: EventTypeEnum.ActionEffect, 
        eventCondition: ["ActionId:regex:^(9898|9897)$", "TargetIndex:1"],
        userControl: true)]
    public void P1_垂直下落范围中段(Event ev, ScriptAccessory sa)
    {
        // 垂直下落只会在死刑后，或旋风后
        if (_ucob.当前阶段 > 1999) return;
        垂直下落绘图(sa);
    }
    
    [ScriptMethod(name: "P1_液体地狱引导范围（转阶段）",
        eventType: EventTypeEnum.PlayActionTimeline, eventCondition: ["SourceDataId:8159", "Id:148"],
        userControl: true)]
    public void P1_液体地狱引导范围转阶段(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 > 1999) return;
        液体地狱引导范围绘图(sa, phaseKeep: false);
    }
    
    [ScriptMethod(name: "P1_液体地狱引导范围（中段）",
        eventType: EventTypeEnum.ActionEffect, 
        eventCondition: ["ActionId:regex:^(9902|9896)$", "TargetIndex:1"],
        userControl: true)]
    public void P1_液体地狱引导范围中段(Event ev, ScriptAccessory sa)
    {
        // 液体地狱只会在阶段开场，或黑球后，或垂直下落后
        if (_ucob.当前阶段 > 1999) return;
        液体地狱引导范围绘图(sa, phaseKeep: true);
    }

    
    [ScriptMethod(name: "P1_拘束器位置记录",
        eventType: EventTypeEnum.ObjectChanged, eventCondition: ["DataId:2001151", "Operate:Add"],
        userControl: Debugging)]
    public void P1_拘束器位置记录(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 > 2001) return;

        var tPos = ev.SourcePosition;
        _ucob.拘束器坐标.Add(tPos);
        sa.DebugMsg($"{tPos.ToStr()}");

        // 基于国服打法，收集完三个拘束器后，进行排序，B -> C -> D
        if (_ucob.拘束器坐标.Count != 3) return;

        _ucob.拘束器坐标 = _ucob.拘束器坐标
            .OrderBy(pos => pos.GetRadian(Center).RadianToRegion(3, 1, true, true))
            .ToList();
        sa.DebugMsg($"排序：{string.Join(", ", _ucob.拘束器坐标.Select(p => p.ToStr()))}");
        _ucob.求解拉怪位置();
    }

    [ScriptMethod(name: "P1_黑球搭档连线",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0076"],
        userControl: true, suppress: 500)]
    public async void P1_黑球搭档连线(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 > 1999) return;
        var cnt = _ucob.拘束器坐标.Count;
        if (cnt != 2) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.Entries.Values.Count(entry => entry.Value >= 100) >= cnt,
            ])) return;

        if (!Debugging && _pd[sa.GetMyIndex()] < 100) return;
        var player1Idx = _pd.GetEntryAtRank(0, true).Key;
        var player2Idx = _pd.GetEntryAtRank(1, true).Key;
        sa.DrawConnection(sa.Data.PartyList[player1Idx], sa.Data.PartyList[player2Idx], 0, 20000,
            $"P1_{_ucob.当前阶段}_黑球搭档连线", new Vector4(1, 1, 0, 1));
    }
    

    [ScriptMethod(name: "P1_黑球指路",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0076"],
        userControl: true, suppress: 500)]
    public async void P1_黑球指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 > 1999) return;
        var cnt = _ucob.拘束器坐标.Count;
        if (cnt is < 1 or > 2) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.Entries.Values.Count(entry => entry.Value >= 100) >= cnt,
            ])) return;
        
        // 将黑球点名玩家添加进 members
        List<PriorityEntry> members = [];
        for (int i = 0; i < cnt; i++)
            members.Add(_pd.GetEntryAtRank(i, true));
        
        // P1 采用就近原则指路
        for (int i = 0; i < members.Count; i++)
        {
            if (!Debugging && members[i].Key != sa.GetMyIndex()) continue;
            var draw = sa.DrawGuidance(sa.Data.PartyList[members[i].Key], _ucob.拘束器坐标[0], 0, 20000, 
                $"P1_{_ucob.当前阶段}_黑球指路{members[i].Key}", sa.Data.DefaultSafeColor, draw: false);
            
            var i1 = i;
            sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Displacement, draw, dp =>
            {
                if (members.Count == 1)
                    dp.TargetPosition = _ucob.拘束器坐标[0];
                else
                {
                    if (sa.GetById(sa.Data.PartyList[members[i1 == 0 ? 1 : 0].Key]) is not { } partnerObj) return;
                    var partnerPos = partnerObj.Position;
                    
                    if (sa.GetById(sa.Data.PartyList[members[i1].Key]) is not { } myObj) return;
                    var myPos = myObj.Position;

                    var myDistanceDelta =
                        Vector3.Distance(myPos, _ucob.拘束器坐标[0]) - Vector3.Distance(myPos, _ucob.拘束器坐标[1]);
                    var partnerDistanceDelta =
                        Vector3.Distance(partnerPos, _ucob.拘束器坐标[0]) - Vector3.Distance(partnerPos, _ucob.拘束器坐标[1]);
                    dp.TargetPosition = myDistanceDelta > partnerDistanceDelta ? _ucob.拘束器坐标[1] : _ucob.拘束器坐标[0];
                }
            });
        }
    }
    
    [ScriptMethod(name: "P1_根据双塔动作转阶段",
        eventType: EventTypeEnum.PlayActionTimeline, eventCondition: ["SourceDataId:8159", "Id:148"],
        userControl: Debugging)]
    public void P1_根据双塔动作转阶段(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 > 1999) return;
        sa.Method.RemoveDraw($".*_{_ucob.当前阶段}.*");
        
        _ucob.当前阶段 = _ucob.当前阶段 switch
        {
            1100 => 1200,
            1200 => 2000,
            _ => 1100,
        };

        if (_ucob.当前阶段 != 2000)
        {
            _ucob.P1.技能序号 = 0;
            _ucob.P1.获得阶段技能循环轴(_ucob.当前阶段);
        }
        else
        {
            if (sa.GetById(ev.SourceId) is not { } obj) return;
            if (obj.DataId != 8159) return;
            // sa.AlphaModify(obj, 1f, currentAlpha => currentAlpha <= 0.6f);
            sa.Method.RemoveDraw("GEN.*");
            sa.Method.RemoveDraw("P1.*");
        }
        sa.DebugMsg($"{_ucob.当前阶段}");
    }
    #endregion P1

    #region P1 Params

    private enum TwinTaniaSkills
    {
        垂直下落,
        旋风,
        死刑,
        液体地狱,
        液体地狱随机,
        黑球,
    }

    private class P1StateParams
    {
        public int 技能序号 = 0;
        public List<TwinTaniaSkills> 技能循环轴 = [TwinTaniaSkills.垂直下落, TwinTaniaSkills.旋风, TwinTaniaSkills.死刑];
        public ulong 双塔尼亚_ObjId = 0;
        public ulong 双塔中心已绘制ObjId = 0;
        public bool 开场下压已触发 = false;
        public int 液体地狱循环轴判断次数 = 0;
        internal const uint 垂直下落 = 9896;
        internal const uint 旋风 = 9898;
        internal const uint 死刑 = 9897;
        internal const uint 液体地狱 = 9901;
        internal const uint 黑球 = 9902;

        public void 获得阶段技能循环轴(int currentPhase)
        {
            // 根据输入的阶段返回技能循环轴
            技能循环轴 = currentPhase switch
            {
                1100 =>
                [
                    TwinTaniaSkills.液体地狱, TwinTaniaSkills.黑球, TwinTaniaSkills.液体地狱, TwinTaniaSkills.死刑,
                    TwinTaniaSkills.黑球, TwinTaniaSkills.旋风, TwinTaniaSkills.垂直下落
                ],
                1200 =>
                [
                    TwinTaniaSkills.液体地狱, TwinTaniaSkills.黑球, TwinTaniaSkills.液体地狱随机, TwinTaniaSkills.死刑,
                    TwinTaniaSkills.垂直下落, TwinTaniaSkills.黑球, TwinTaniaSkills.旋风, TwinTaniaSkills.垂直下落
                ],
                _ =>
                [
                    TwinTaniaSkills.垂直下落, TwinTaniaSkills.旋风, TwinTaniaSkills.死刑
                ],
            };
        }

        public void 增加循环技能序号()
        {
            if (技能循环轴.Count == 0) return;
            技能序号 = (技能序号 + 1) % 技能循环轴.Count;
        }
    }

    #endregion P1 Params
}
