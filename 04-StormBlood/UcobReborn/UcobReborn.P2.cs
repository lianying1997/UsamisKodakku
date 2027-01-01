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
        public readonly P2StateParams P2 = new();
    }

    #region P2

    [ScriptMethod(name: "———————— 《P2》 ————————",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P2_分割线(Event ev, ScriptAccessory sa)
    {
    }

    #endregion P2

    #region P2 Params

    private enum NaelQuoteSkills
    {
        钢铁,
        月环,
        分摊,
        月华冲,
        凶鸟冲,
        陨石流,
    }

    private class P2StateParams
    {
        public ulong 奈尔_ObjId = 0;
    }

    #endregion P2 Params
}
