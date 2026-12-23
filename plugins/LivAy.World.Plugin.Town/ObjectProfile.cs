using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Hashing;
using LivAy.World.Kernel.Persistence;
using LivAy.World.Kernel.View;

namespace LivAy.World.Plugin.Town
{
    /// <summary>Liv-Ay static/behavioral 어휘의 로컬 저작 정보. 비공개 정보는 View에 투영하지 않는다.</summary>
    [ComponentSchema("ObjectProfile",1)]
    public sealed class ObjectProfile : IPortableComponent, IPropertyViewSource
    {
        public SortedDictionary<string,string> Attributes = new SortedDictionary<string,string>(StringComparer.Ordinal);
        public string Get(string key,string fallback="") => Attributes.TryGetValue(key,out var value) ? value : fallback;
        public IComponent Clone() => new ObjectProfile { Attributes = new SortedDictionary<string,string>(Attributes,StringComparer.Ordinal) };
        public void HashInto(StateHasher h)
        { h.Add(Attributes.Count);foreach(var kv in Attributes) { h.Add(kv.Key);h.Add(kv.Value); } }
        public IEnumerable<KeyValuePair<string,string>> PublicProperties()
        {
            foreach(var kv in Attributes)
                if(kv.Key!="static.secret" && kv.Key!="static.hidden" && kv.Key!="static.forbidden") yield return kv;
        }
        public void WriteFields(IDictionary<string,string> fields) { foreach(var kv in Attributes) fields[kv.Key]=kv.Value; }
        public void ReadFields(IReadOnlyDictionary<string,string> fields)
        {
            if(fields.Count>96) throw new InvalidOperationException("ObjectProfile capacity");
            var values=new SortedDictionary<string,string>(StringComparer.Ordinal);
            foreach(var kv in fields)
            {
                if(kv.Key.Length>64 || kv.Value==null || kv.Value.Length>512) throw new InvalidOperationException("ObjectProfile bounded fields required");
                values.Add(kv.Key,kv.Value);
            }
            Attributes=values;
        }
    }
}
