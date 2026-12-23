using System.Collections.Generic;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.AgentRuntime
{
    /// <summary>마을 저작 데이터. 충돌 지도와 Unity 배경이 같은 건물·나무 위치를 읽는다.</summary>
    public static class TownLayout
    {
        public const int Width = 48, Height = 36, OffsetX = 18, OffsetY = 14;
        public readonly struct Building
        {
            public readonly int X, Y, Width, Depth;
            public readonly string Kind;
            public Building(int x, int y, int width, int depth, string kind = "house")
            { X = x; Y = y; Width = width; Depth = depth; Kind = kind; }
        }
        public static IReadOnlyList<Building> Buildings { get; } = new[] {
            new Building(10, 6, 4, 3), new Building(17, 6, 4, 3),
            new Building(28, 6, 4, 3), new Building(36, 7, 5, 3),
            new Building(9, 27, 5, 3), new Building(17, 27, 4, 3),
            new Building(28, 27, 4, 3), new Building(36, 27, 5, 3),
            new Building(9, 15, 5, 4, "smith"), new Building(35, 15, 6, 4, "inn"),
            new Building(22, 29, 5, 5, "hall"), new Building(36, 2, 6, 3, "barn")
        };
        public static IReadOnlyList<GridPos> Trees { get; } = new[] {
            new GridPos(3,17),new GridPos(4,21),new GridPos(3,26),new GridPos(5,31),
            new GridPos(3,33),new GridPos(8,33),new GridPos(14,32),new GridPos(32,33),
            new GridPos(42,32),new GridPos(45,28),new GridPos(45,23),new GridPos(45,13),
            new GridPos(45,8),new GridPos(45,3),new GridPos(30,2),new GridPos(24,2),
            new GridPos(17,2),new GridPos(12,2),new GridPos(3,3),new GridPos(2,12),
            new GridPos(15,22),new GridPos(32,22),new GridPos(15,12),new GridPos(32,12)
        };
        public static bool IsWater(int x, int y) => (x-6)*(x-6)*9 + (y-8)*(y-8)*16 <= 144;
        public static bool IsRoad(int x, int y) => System.Math.Abs(y-18)<=1 || System.Math.Abs(x-24)<=1
            || ((y==11 || y==24 || y==5 || y==26) && x>=8 && x<=43)
            || ((x==16 || x==33 || x==43) && y>=5 && y<=27);
        public static Region CreateRegion()
        {
            var region = new Region("main", Width, Height) { Description = "광장·주택·여관·대장간·농경지·연못이 있는 마을" };
            for(int y=0;y<Height;y++) for(int x=0;x<Width;x++)
                if(x==0 || y==0 || x==Width-1 || y==Height-1 || IsWater(x,y))
                    region.SetBlocked(new GridPos(x,y),true);
            foreach(var b in Buildings)
                for(int y=b.Y;y<b.Y+b.Depth;y++) for(int x=b.X;x<b.X+b.Width;x++)
                    region.SetBlocked(new GridPos(x,y),true);
            foreach(var t in Trees) region.SetBlocked(t,true);
            return region;
        }
    }
}
