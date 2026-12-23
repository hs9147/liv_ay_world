using System;
using System.Collections.Generic;
using System.Globalization;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Hashing;
using LivAy.World.Kernel.Persistence;
using LivAy.World.Plugin.Town;

namespace LivAy.World.Plugin.Village
{
    public sealed class VillageInteraction : IPortable,IEntityAgentCommand,ICommandPayloadSnapshot
    {
        public EntityId Actor,Target;
        EntityId IEntityAgentCommand.Entity=>Actor;
        public string Action="",RequestId="";
        public long ControlRevision;
        public object SnapshotForLog()=>MemberwiseClone();
        public string Fingerprint()
        { var h=new StateHasher();h.Add(Actor.ToString());h.Add(Target.ToString());h.Add(Action);h.Add(ControlRevision);return h.Hash.ToString("x16"); }
        public void WriteFields(IDictionary<string,string> f)
        { f["actor"]=Actor.ToString();f["target"]=Target.ToString();f["action"]=Action;f["requestId"]=RequestId;f["controlRevision"]=ControlRevision.ToString(CultureInfo.InvariantCulture); }
        public void ReadFields(IReadOnlyDictionary<string,string> f)
        {
            if(!EntityId.TryParse(f["actor"],out Actor) || !EntityId.TryParse(f["target"],out Target)) throw new FormatException("interaction bodies");
            Action=f["action"];RequestId=f["requestId"];ControlRevision=long.Parse(f["controlRevision"],CultureInfo.InvariantCulture);
        }
        public static string DefaultAction(ObjectProfile target)
        {
            switch(target.Get("kind"))
            {
                case "character":return "greet";
                case "water":return "drink";
                case "tree":case "field":return "work";
                case "gate":return "passage";
                case "building":return target.Get("object.purpose")=="inn" || target.Get("object.purpose")=="barn" ? "trade" : "rest";
                default:return "";
            }
        }
    }
}
