using LivAy.World.Plugin.Town;
using System.Text.Json;
using LivAy.World.Plugin.Village;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.WorldModel;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.Plugin.StoryAdapter;

internal static class TownProfileExport
{
    internal static void Write(string output,WorldState world)
    {
        var characters=new List<object>();var objects=new List<object>();
        foreach(var kv in world.Components.Store<ObjectProfile>().Ordered())
        {
            var p=kv.Value;var position=world.Components.Store<GridPosition>().Get(kv.Key);
            var fields=p.PublicProperties().ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
            objects.Add(new { entity_id=kv.Key.ToString(),id=p.Get("id"),kind=p.Get("kind"),attributes=fields,
                region_id=position.RegionId,x=position.Value.X,y=position.Value.Y,
                condition=world.Components.HasSchema("VillageCondition") ? world.Components.Store<VillageCondition>().Get(kv.Key) : null,
                inventory=world.Components.HasSchema("VillageInventory") ? world.Components.Store<VillageInventory>().Get(kv.Key) : null,
                motion=world.Components.HasSchema("PhysicalMotion") && world.Components.Store<PhysicalMotion>().TryGet(kv.Key,out var motion) ? motion : null });
            if(p.Get("kind")!="character") continue;
            Dictionary<string,object> Section(string prefix)=>fields.Where(x=>x.Key.StartsWith(prefix,StringComparison.Ordinal))
                .ToDictionary(x=>x.Key[prefix.Length..],x=>(object)x.Value,StringComparer.Ordinal);
            var stat=Section("static.");stat["age"]=int.Parse(p.Get("static.age"));stat.Remove("character_id");
            var n=world.Components.Store<NarrativeState>().Get(kv.Key);
            var relations=n.Relations.ToDictionary(x=>x.Key,x=>new { affection=x.Value.Affection,hostility=x.Value.Hostility,trust=x.Value.Trust,fear=x.Value.Fear });
            characters.Add(new { character_id=n.CharacterId,@static=stat,behavioral=Section("behavioral."),relationships=relations,
                current_state=new { joy=n.Joy,anger=n.Anger,sadness=n.Sadness,pleasure=n.Pleasure },source=p.Get("source") });
        }
        var options=new JsonSerializerOptions { WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        File.WriteAllText(Path.Combine(output,"characters.json"),JsonSerializer.Serialize(characters,options));
        File.WriteAllText(Path.Combine(output,"objects.json"),JsonSerializer.Serialize(objects,options));
    }
}
