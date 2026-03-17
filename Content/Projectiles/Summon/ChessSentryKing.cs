using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;

using Microsoft.Xna.Framework.Graphics;
using SummonerExpansionMod.Content.Buffs.Summon;
using SummonerExpansionMod.ModUtils;
using SummonerExpansionMod.Initialization;

namespace SummonerExpansionMod.Content.Projectiles.Summon
{
    /// <summary>
    /// 象棋哨兵·王。核心枢纽，不造成伤害，后续将连接全场其他棋子并控制移动。
    /// </summary>
    public class ChessSentryKing : ModProjectile
    {
        /* ------------------ constants ------------------ */
        public const float Gravity = 0.6f;
        public const float MaxGravity = 20f;
        public override string Texture => ModGlobal.MOD_TEXTURE_PATH + "Projectiles/ChessSentryKing";

        /* ------------------ variables ------------------ */
        private Vector2 FakeOnGroundPos;
        private bool FakeOnGround;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.MinionSacrificable[Projectile.type] = true;
            ProjectileID.Sets.MinionTargettingFeature[Projectile.type] = true;
            Main.projFrames[Projectile.type] = 1;
        }

        public override void SetDefaults()
        {
            Projectile.width = 38;
            Projectile.height = 72;
            Projectile.friendly = false;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.penetrate = -1;
            Projectile.sentry = true;
            Projectile.aiStyle = -1;
            Projectile.timeLeft = Projectile.SentryLifeTime;
            Projectile.DamageType = DamageClass.Summon;
            Projectile.netImportant = true;
        }

        public override void OnSpawn(IEntitySource source)
        {
            FakeOnGroundPos = Projectile.Center + new Vector2(0, Projectile.height);
            FakeOnGround = false;
        }


        public override void AI()
        {
            // 重力落地
            Projectile.velocity.Y += Gravity;
            if (Projectile.velocity.Y > MaxGravity)
                Projectile.velocity.Y = MaxGravity;
            if(Projectile.Center.Y > FakeOnGroundPos.Y)
            {
                Projectile.velocity.Y = 0f;
                if(!FakeOnGround)
                {
                    FakeOnGround = true;
                    Projectile.netUpdate = true;
                    SoundEngine.PlaySound(SoundID.Dig, Projectile.Center);
                }
            }

            // TODO: 收集同 owner 的象棋哨兵、绘制锁链、控制其他棋子移动等
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            if(Projectile.velocity.X != 0f) Projectile.netUpdate = true;
            Projectile.velocity.X = 0f;
            return false;
        }
    }
}
