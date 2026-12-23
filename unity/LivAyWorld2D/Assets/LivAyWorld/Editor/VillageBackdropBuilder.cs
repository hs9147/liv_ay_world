#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using LivAy.World.AgentRuntime;
using UnityEditor;
using UnityEngine;

namespace LivAy.World.View.Unity2D.EditorTools
{
    /// <summary>공유 TownLayout에서 재질별 배치 메시를 굽는다. 실행 중 메시 생성·물리 충돌 없음.</summary>
    public static class VillageBackdropBuilder
    {
        private const string Folder="Assets/LivAyWorld/Art/Village";
        private static readonly Dictionary<string,Batch> Batches=new Dictionary<string,Batch>();
        private sealed class Batch
        {
            public Color Color;
            public readonly List<Vector3> Vertices=new List<Vector3>();
            public readonly List<int> Triangles=new List<int>();
            public void Tri(Vector3 a,Vector3 b,Vector3 c)
            { int n=Vertices.Count; Vertices.Add(a);Vertices.Add(b);Vertices.Add(c);Triangles.Add(n);Triangles.Add(n+1);Triangles.Add(n+2); }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d) { Tri(a,b,c);Tri(a,c,d); }
        }
        private static Vector3 V(float x,float y,float h) => new Vector3(x,y,-h);
        private static Batch Mat(string id,Color color)
        {
            if(!Batches.TryGetValue(id,out var batch)) { batch=new Batch { Color=color };Batches.Add(id,batch); }
            return batch;
        }
        private static Batch Grass=>Mat("Grass",new Color(.34f,.46f,.25f));
        private static Batch Wood=>Mat("Timber",new Color(.28f,.18f,.11f));
        private static Batch Stone=>Mat("Stone",new Color(.48f,.48f,.43f));
        private static Batch Wall=>Mat("Plaster",new Color(.83f,.74f,.56f));
        private static Batch Roof=>Mat("Terracotta",new Color(.59f,.24f,.14f));
        private static void Box(Batch b,float x,float y,float w,float d,float bottom,float top)
        {
            float x0=x-w/2,x1=x+w/2,y0=y-d/2,y1=y+d/2;
            b.Quad(V(x0,y0,top),V(x0,y1,top),V(x1,y1,top),V(x1,y0,top));
            b.Quad(V(x0,y0,bottom),V(x0,y0,top),V(x1,y0,top),V(x1,y0,bottom));
            b.Quad(V(x1,y0,bottom),V(x1,y0,top),V(x1,y1,top),V(x1,y1,bottom));
            b.Quad(V(x1,y1,bottom),V(x1,y1,top),V(x0,y1,top),V(x0,y1,bottom));
            b.Quad(V(x0,y1,bottom),V(x0,y1,top),V(x0,y0,top),V(x0,y0,bottom));
        }
        private static void Gable(Batch b,float x,float y,float w,float d,float eave,float peak)
        {
            var a=V(x-w/2,y-d/2,eave);var c=V(x+w/2,y-d/2,eave);var p=V(x,y-d/2,peak);
            var aa=V(x-w/2,y+d/2,eave);var cc=V(x+w/2,y+d/2,eave);var pp=V(x,y+d/2,peak);
            b.Tri(a,p,c);b.Tri(aa,cc,pp);b.Quad(a,aa,pp,p);b.Quad(p,pp,cc,c);
        }
        private static void Cone(Batch b,float x,float y,float radius,float bottom,float top)
        {
            for(int i=0;i<7;i++)
            {
                float a=i*Mathf.PI*2/7,c=(i+1)*Mathf.PI*2/7;
                b.Tri(V(x+Mathf.Cos(a)*radius,y+Mathf.Sin(a)*radius,bottom),V(x,y,top),
                    V(x+Mathf.Cos(c)*radius,y+Mathf.Sin(c)*radius,bottom));
            }
        }
        [MenuItem("LivAy/Build Village Background")]
        public static void Build()
        {
            Batches.Clear();Directory.CreateDirectory(Folder);Directory.CreateDirectory("Assets/Resources");AssetDatabase.Refresh();
            var paving=Mat("Paving",new Color(.66f,.62f,.51f));
            var earth=Mat("Earth",new Color(.38f,.27f,.16f));
            var leaves=Mat("Leaves",new Color(.19f,.34f,.18f));
            var lightLeaves=Mat("LeavesLight",new Color(.37f,.49f,.23f));
            var water=Mat("Water",new Color(.22f,.49f,.56f));
            var window=Mat("Windows",new Color(.18f,.28f,.30f));
            var wheat=Mat("Wheat",new Color(.72f,.63f,.30f));
            var slate=Mat("Slate",new Color(.26f,.34f,.37f));
            var red=Mat("Barn",new Color(.49f,.20f,.15f));
            var grassLight=Mat("GrassLight",new Color(.39f,.49f,.28f));
            for(int y=0;y<TownLayout.Height;y++) for(int x=0;x<TownLayout.Width;x++)
            {
                bool wet=TownLayout.IsWater(x,y);
                bool square=x>=19 && x<=29 && y>=14 && y<=22;
                Batch b=wet ? water : square || TownLayout.IsRoad(x,y) ? paving : (x*13+y*7)%11<3 ? grassLight : Grass;
                Box(b,x,y,1,1,-.3f,wet ? -.05f : 0f);
                if(square && !wet && !TownLayout.IsRoad(x,y) && (x+y)%2==0)
                    Box(Stone,x,y,.92f,.92f,0,.012f);
            }
            // 농작물은 발밑 장식이며 통행을 막지 않는다.
            for(int y=2;y<=8;y++) for(int x=28;x<=33;x++)
            {
                Box(earth,x,y,.92f,.92f,0,.025f);
                for(int k=0;k<3;k++) Box(wheat,x-.28f+k*.28f,y,.07f,.7f,.03f,.32f+((x+y)%3)*.06f);
            }
            for(int i=0;i<TownLayout.Buildings.Count;i++)
            {
                var b=TownLayout.Buildings[i]; float x=b.X+(b.Width-1)*.5f,y=b.Y+(b.Depth-1)*.5f;
                float h=b.Kind=="hall" ? 4.2f : b.Kind=="inn" ? 3.6f : b.Kind=="barn" ? 2.8f : 2.5f;
                Box(Stone,x,y,b.Width,b.Depth,0,.25f);
                Box(b.Kind=="barn" ? red : Wall,x,y,b.Width-.1f,b.Depth-.1f,.25f,h);
                var roof=b.Kind=="hall" || b.Kind=="smith" ? slate : Roof;
                Gable(roof,x,y,b.Width+.5f,b.Depth+.5f,h,h+1.3f);
                float front=b.Y-.52f;
                Box(Wood,x,front,.85f,.06f,.15f,1.7f);
                foreach(float side in new[] {-1f,1f})
                {
                    Box(window,x+side*(b.Width*.3f),front,.7f,.07f,1.0f,1.75f);
                    Box(Wood,x+side*(b.Width*.3f),front-.02f,.78f,.08f,1.32f,1.42f);
                    Box(Wood,x+side*(b.Width*.3f),front-.02f,.08f,.08f,1f,1.75f);
                }
                foreach(float side in new[] {-1f,1f}) Box(Wood,x+side*(b.Width*.5f-.14f),front,.15f,.12f,.15f,h);
                Box(Wood,x,front,b.Width,.10f,h-.22f,h-.07f);
                if(b.Kind!="barn") Box(Stone,x+b.Width*.27f,y+.3f,.65f,.6f,h-.2f,h+1.7f);
                if(b.Kind=="hall")
                {
                    Box(Stone,x,y-1f,1.7f,1.7f,h,h+3f);
                    Gable(slate,x,y-1f,2f,2f,h+3f,h+4.4f);
                    Box(window,x,y-1.87f,.7f,.05f,h+1f,h+2.1f);
                }
                if(b.Kind=="inn")
                {
                    Box(Wood,x,front-.4f,b.Width,.12f,2f,2.15f);
                    Box(Mat("Awning",new Color(.76f,.53f,.28f)),x,front-.35f,b.Width,1f,2.15f,2.25f);
                }
            }
            foreach(var t in TownLayout.Trees)
            {
                Box(Wood,t.X,t.Y,.35f,.35f,0,2.2f);
                Cone((t.X+t.Y)%2==0 ? leaves : lightLeaves,t.X,t.Y,1.1f,1.3f,3.7f);
                Cone(leaves,t.X,t.Y,.8f,2.4f,4.4f);
            }
            // 이동 불가 경계 셀과 일치하는 목책.
            for(int x=0;x<TownLayout.Width;x++) foreach(int y in new[] {0,TownLayout.Height-1}) Fence(x,y,true);
            for(int y=1;y<TownLayout.Height-1;y++) foreach(int x in new[] {0,TownLayout.Width-1}) Fence(x,y,false);
            var root=new GameObject("Village 48x36");
            try
            {
                foreach(var kv in Batches)
                {
                    string meshPath=Folder+"/"+kv.Key+".asset",materialPath=Folder+"/"+kv.Key+".mat";
                    var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);bool newMesh=mesh==null;
                    if(newMesh) mesh=new Mesh { name=kv.Key }; else mesh.Clear();
                    mesh.SetVertices(kv.Value.Vertices);mesh.SetTriangles(kv.Value.Triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
                    if(newMesh) AssetDatabase.CreateAsset(mesh,meshPath);else EditorUtility.SetDirty(mesh);
                    var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);bool newMat=material==null;
                    if(newMat) material=new Material(Shader.Find("Standard"));
                    material.color=kv.Value.Color;material.SetFloat("_Glossiness",.08f);material.enableInstancing=true;
                    if(newMat) AssetDatabase.CreateAsset(material,materialPath);else EditorUtility.SetDirty(material);
                    var go=new GameObject(kv.Key);go.transform.SetParent(root.transform,false);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
                }
                PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/LivAyVillage.prefab");AssetDatabase.SaveAssets();
                Debug.Log("VILLAGE_BACKGROUND_BUILT: 48x36 buildings="+TownLayout.Buildings.Count+" batches="+Batches.Count);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        private static void Fence(int x,int y,bool horizontal)
        {
            Box(Wood,x,y,.13f,.13f,0,.85f);
            Box(Wood,x,y,horizontal ? 1f : .08f,horizontal ? .08f : 1f,.28f,.36f);
            Box(Wood,x,y,horizontal ? 1f : .08f,horizontal ? .08f : 1f,.65f,.73f);
        }
    }
}
#endif
