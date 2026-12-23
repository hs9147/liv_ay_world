using System;
using System.Collections.Generic;
using System.Globalization;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Persistence;
using LivAy.World.Kernel.Hashing;
using LivAy.World.Kernel.Simulation;
namespace LivAy.World.Plugin.Village
{
    [ComponentSchema("PhysicalMotion",1)]
    public sealed class PhysicalMotion : IPortableComponent, IMetricMotion
    {
        public int CellMillimetres { get; set; } = 2000;
        public int TickRate { get; set; } = 15;
        public int SpeedMillimetresPerSecond { get; set; } = 1400;
        public int ProgressMillimetres { get; set; } = 0;
        public int FractionRemainder { get; set; } = 0;
        public int NextX { get; set; } = 0;
        public int NextY { get; set; } = 0;
        public bool SegmentActive { get; set; } = false;
        public long PositionMillimetresX { get; set; } = 0;
        public long PositionMillimetresY { get; set; } = 0;
        public long TravelledMillimetres { get; set; } = 0;
        public IComponent Clone() => (PhysicalMotion)MemberwiseClone();
        public void HashInto(StateHasher h)
        {
            h.Add(CellMillimetres);
            h.Add(TickRate);
            h.Add(SpeedMillimetresPerSecond);
            h.Add(ProgressMillimetres);
            h.Add(FractionRemainder);
            h.Add(NextX);
            h.Add(NextY);
            h.Add(SegmentActive);
            h.Add(PositionMillimetresX);
            h.Add(PositionMillimetresY);
            h.Add(TravelledMillimetres);
        }
        public void WriteFields(IDictionary<string,string> f)
        {
            f["CellMillimetres"]=CellMillimetres.ToString(CultureInfo.InvariantCulture);
            f["TickRate"]=TickRate.ToString(CultureInfo.InvariantCulture);
            f["SpeedMillimetresPerSecond"]=SpeedMillimetresPerSecond.ToString(CultureInfo.InvariantCulture);
            f["ProgressMillimetres"]=ProgressMillimetres.ToString(CultureInfo.InvariantCulture);
            f["FractionRemainder"]=FractionRemainder.ToString(CultureInfo.InvariantCulture);
            f["NextX"]=NextX.ToString(CultureInfo.InvariantCulture);
            f["NextY"]=NextY.ToString(CultureInfo.InvariantCulture);
            f["SegmentActive"]=(SegmentActive ? "1" : "0");
            f["PositionMillimetresX"]=PositionMillimetresX.ToString(CultureInfo.InvariantCulture);
            f["PositionMillimetresY"]=PositionMillimetresY.ToString(CultureInfo.InvariantCulture);
            f["TravelledMillimetres"]=TravelledMillimetres.ToString(CultureInfo.InvariantCulture);
        }
        public void ReadFields(IReadOnlyDictionary<string,string> f)
        {
            CellMillimetres=int.Parse(f["CellMillimetres"],CultureInfo.InvariantCulture);
            TickRate=int.Parse(f["TickRate"],CultureInfo.InvariantCulture);
            SpeedMillimetresPerSecond=int.Parse(f["SpeedMillimetresPerSecond"],CultureInfo.InvariantCulture);
            ProgressMillimetres=int.Parse(f["ProgressMillimetres"],CultureInfo.InvariantCulture);
            FractionRemainder=int.Parse(f["FractionRemainder"],CultureInfo.InvariantCulture);
            NextX=int.Parse(f["NextX"],CultureInfo.InvariantCulture);
            NextY=int.Parse(f["NextY"],CultureInfo.InvariantCulture);
            SegmentActive=f["SegmentActive"]=="1";
            PositionMillimetresX=long.Parse(f["PositionMillimetresX"],CultureInfo.InvariantCulture);
            PositionMillimetresY=long.Parse(f["PositionMillimetresY"],CultureInfo.InvariantCulture);
            TravelledMillimetres=long.Parse(f["TravelledMillimetres"],CultureInfo.InvariantCulture);
            if(CellMillimetres<100 || CellMillimetres>10000 || TickRate<1 || TickRate>120 || SpeedMillimetresPerSecond<1 || SpeedMillimetresPerSecond>8000 || ProgressMillimetres<0 || ProgressMillimetres>=CellMillimetres || FractionRemainder<0 || FractionRemainder>=TickRate) throw new FormatException("invalid metric motion");
        }
    }
    [ComponentSchema("VillageCondition",1)]
    public sealed class VillageCondition : IPortableComponent, IMovementLock, LivAy.World.Kernel.View.IVisualStateSource
    {
        public long UsePointXMillimetres { get; set; } = 0;
        public long UsePointYMillimetres { get; set; } = 0;
        public int Energy { get; set; } = 100;
        public int Hunger { get; set; } = 20;
        public int Thirst { get; set; } = 20;
        public long NextInteractionTick { get; set; } = 0;
        public long BusyUntilTick { get; set; } = 0;
        public string PendingAction { get; set; } = "";
        public string PendingTarget { get; set; } = "";
        public long PendingControlRevision { get; set; } = 0;
        public string LastAction { get; set; } = "";
        public string LastResult { get; set; } = "";
        public string LastRequest { get; set; } = "";
        public string LastFingerprint { get; set; } = "";
        public int CompletedInteractions { get; set; } = 0;
        public long LastVitalTick { get; set; } = 0;
        public long FatigueDistanceMillimetres { get; set; } = 0;
        public string GetVisualState(long tick)=>PendingAction.Length>0 && BusyUntilTick>tick ? PendingAction : "";
        public bool MovementLocked(long tick) => PendingAction.Length>0 && BusyUntilTick>tick;
        public IComponent Clone() => (VillageCondition)MemberwiseClone();
        public void HashInto(StateHasher h)
        {
            h.Add(UsePointXMillimetres);
            h.Add(UsePointYMillimetres);
            h.Add(Energy);
            h.Add(Hunger);
            h.Add(Thirst);
            h.Add(NextInteractionTick);
            h.Add(BusyUntilTick);
            h.Add(PendingAction);
            h.Add(PendingTarget);
            h.Add(PendingControlRevision);
            h.Add(LastAction);
            h.Add(LastResult);
            h.Add(LastRequest);
            h.Add(LastFingerprint);
            h.Add(CompletedInteractions);
            h.Add(LastVitalTick);
            h.Add(FatigueDistanceMillimetres);
        }
        public void WriteFields(IDictionary<string,string> f)
        {
            f["UsePointXMillimetres"]=UsePointXMillimetres.ToString(CultureInfo.InvariantCulture);
            f["UsePointYMillimetres"]=UsePointYMillimetres.ToString(CultureInfo.InvariantCulture);
            f["Energy"]=Energy.ToString(CultureInfo.InvariantCulture);
            f["Hunger"]=Hunger.ToString(CultureInfo.InvariantCulture);
            f["Thirst"]=Thirst.ToString(CultureInfo.InvariantCulture);
            f["NextInteractionTick"]=NextInteractionTick.ToString(CultureInfo.InvariantCulture);
            f["BusyUntilTick"]=BusyUntilTick.ToString(CultureInfo.InvariantCulture);
            f["PendingAction"]=PendingAction;
            f["PendingTarget"]=PendingTarget;
            f["PendingControlRevision"]=PendingControlRevision.ToString(CultureInfo.InvariantCulture);
            f["LastAction"]=LastAction;
            f["LastResult"]=LastResult;
            f["LastRequest"]=LastRequest;
            f["LastFingerprint"]=LastFingerprint;
            f["CompletedInteractions"]=CompletedInteractions.ToString(CultureInfo.InvariantCulture);
            f["LastVitalTick"]=LastVitalTick.ToString(CultureInfo.InvariantCulture);
            f["FatigueDistanceMillimetres"]=FatigueDistanceMillimetres.ToString(CultureInfo.InvariantCulture);
        }
        public void ReadFields(IReadOnlyDictionary<string,string> f)
        {
            UsePointXMillimetres=long.Parse(f["UsePointXMillimetres"],CultureInfo.InvariantCulture);
            UsePointYMillimetres=long.Parse(f["UsePointYMillimetres"],CultureInfo.InvariantCulture);
            Energy=int.Parse(f["Energy"],CultureInfo.InvariantCulture);
            Hunger=int.Parse(f["Hunger"],CultureInfo.InvariantCulture);
            Thirst=int.Parse(f["Thirst"],CultureInfo.InvariantCulture);
            NextInteractionTick=long.Parse(f["NextInteractionTick"],CultureInfo.InvariantCulture);
            BusyUntilTick=long.Parse(f["BusyUntilTick"],CultureInfo.InvariantCulture);
            PendingAction=f["PendingAction"];
            PendingTarget=f["PendingTarget"];
            PendingControlRevision=long.Parse(f["PendingControlRevision"],CultureInfo.InvariantCulture);
            LastAction=f["LastAction"];
            LastResult=f["LastResult"];
            LastRequest=f["LastRequest"];
            LastFingerprint=f["LastFingerprint"];
            CompletedInteractions=int.Parse(f["CompletedInteractions"],CultureInfo.InvariantCulture);
            LastVitalTick=long.Parse(f["LastVitalTick"],CultureInfo.InvariantCulture);
            FatigueDistanceMillimetres=long.Parse(f["FatigueDistanceMillimetres"],CultureInfo.InvariantCulture);
            if(Energy<0 || Energy>100 || Hunger<0 || Hunger>100 || Thirst<0 || Thirst>100) throw new FormatException("condition bounds");
        }
    }
    [ComponentSchema("VillageInventory",1)]
    public sealed class VillageInventory : IPortableComponent
    {
        public int Coins { get; set; } = 20;
        public int Grain { get; set; } = 0;
        public int Bread { get; set; } = 2;
        public int Wood { get; set; } = 0;
        public int ServiceCount { get; set; } = 0;
        public IComponent Clone() => (VillageInventory)MemberwiseClone();
        public void HashInto(StateHasher h)
        {
            h.Add(Coins);
            h.Add(Grain);
            h.Add(Bread);
            h.Add(Wood);
            h.Add(ServiceCount);
        }
        public void WriteFields(IDictionary<string,string> f)
        {
            f["Coins"]=Coins.ToString(CultureInfo.InvariantCulture);
            f["Grain"]=Grain.ToString(CultureInfo.InvariantCulture);
            f["Bread"]=Bread.ToString(CultureInfo.InvariantCulture);
            f["Wood"]=Wood.ToString(CultureInfo.InvariantCulture);
            f["ServiceCount"]=ServiceCount.ToString(CultureInfo.InvariantCulture);
        }
        public void ReadFields(IReadOnlyDictionary<string,string> f)
        {
            Coins=int.Parse(f["Coins"],CultureInfo.InvariantCulture);
            Grain=int.Parse(f["Grain"],CultureInfo.InvariantCulture);
            Bread=int.Parse(f["Bread"],CultureInfo.InvariantCulture);
            Wood=int.Parse(f["Wood"],CultureInfo.InvariantCulture);
            ServiceCount=int.Parse(f["ServiceCount"],CultureInfo.InvariantCulture);
            if(Coins<0 || Grain<0 || Bread<0 || Wood<0 || ServiceCount<0 || Coins>1000000 || Grain>1000000 || Bread>1000000 || Wood>1000000 || ServiceCount>1000000) throw new FormatException("inventory bounds");
        }
    }
}
