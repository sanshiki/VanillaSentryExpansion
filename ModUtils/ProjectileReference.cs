using Terraria;
using System.IO;

namespace SummonerExpansionMod.ModUtils
{
    public struct ProjectileReference
    {
        public int Identity = -1;
        public int WhoAmI = -1;
        public int Owner = -1;
        public int Type = -1;

        public void Clear()
        {
            Identity = -1;
            WhoAmI = -1;
            Owner = -1;
            Type = -1;
        }

        public ProjectileReference(Projectile projectile)
        {
            Set(projectile);
        }

        public void Set(Projectile projectile)
        {
            Identity = projectile.identity;
            WhoAmI = projectile.whoAmI;
            Owner = projectile.owner;
            Type = projectile.type;
        }

        public bool IsValid()
        {
            return Identity >= 0 && WhoAmI >= 0 && Owner >= 0 && Type >= 0;
        }

        public Projectile Get()
        {
            if(!IsValid()) return null;
            // 1️⃣ 先尝试缓存命中
            if (Main.projectile.IndexInRange(WhoAmI))
            {
                Projectile cached = Main.projectile[WhoAmI];

                if (cached.active && cached.identity == Identity && cached.owner == Owner && cached.type == Type)
                {
                    // Main.NewText("Projectile cached hit: "+Identity+" "+WhoAmI+" "+cached.type);
                    return cached;
                }
            }

            // 2️⃣ fallback 查找
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile proj = Main.projectile[i];

                if (proj.active && proj.identity == Identity && proj.owner == Owner && proj.type == Type)
                {
                    WhoAmI = i; // 更新缓存
                    // Main.NewText("Projectile fallback hit: "+Identity+" "+WhoAmI+" "+proj.type);
                    return proj;
                }
            }

            // Main.NewText("Projectile not found: "+Identity);
            return null;
        }

        public void SendExtraAI(BinaryWriter writer)
        {
            writer.Write(Identity);
            writer.Write(WhoAmI);
            writer.Write(Owner);
            writer.Write(Type);
        }

        public void ReceiveExtraAI(BinaryReader reader)
        {
            Identity = reader.ReadInt32();
            WhoAmI = reader.ReadInt32();
            Owner = reader.ReadInt32();
            Type = reader.ReadInt32();
        }
    }
}