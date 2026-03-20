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
    /// 象棋哨兵·兵。
    /// </summary>
    public class ChessSentryPawn : ChessSentryAbstract
    {
        public override string Texture => ModGlobal.MOD_TEXTURE_PATH + "Projectiles/ChessSentryPawn";

        /* ------------------ variables ------------------ */
        private ProjectileReference ChessboardEffProjRef;
        private ProjectileReference KingProjRef;
        private ProjectileReference ChainProjRef;

        public override ChessPieceKind Kind => ChessPieceKind.Pawn;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.MinionSacrificable[Projectile.type] = true;
            ProjectileID.Sets.MinionTargettingFeature[Projectile.type] = true;
            Main.projFrames[Projectile.type] = 1;
        }

        public override void SetDefaults()
        {
            Projectile.width = 38;
            Projectile.height = 66;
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
            base.OnSpawn(source);
            List<int> KingIDs = MinionAIHelper.SearchForProjectiles(ModProjectileID.ChessSentryKing, Projectile.Center, 1000f);
            if(KingIDs.Count == 1)
            {
                Projectile KingProj = Main.projectile[KingIDs[0]];
                KingProjRef.Set(KingProj);
                if(Projectile.owner == Main.myPlayer)
                {
                    Projectile ChainProj = Projectile.NewProjectileDirect(
                        Projectile.GetSource_FromAI(),
                        Projectile.Center,
                        Vector2.Zero,
                        ModProjectileID.ChessSentryChain,
                        0,
                        0,
                        Projectile.owner,
                        KingProj.Center.X,
                        KingProj.Center.Y
                    );
                    ChainProjRef.Set(ChainProj);
                }
            }
            else
            {
                Projectile.timeLeft = 0;
            }
        }

        protected override void OnFirstLand()
        {
            SoundEngine.PlaySound(SoundID.Dig, Projectile.Center);
            Projectile chessboardEffProj = Projectile.NewProjectileDirect(
                Projectile.GetSource_FromAI(),
                Projectile.Center + new Vector2(0, Projectile.height / 2),
                Vector2.Zero,
                ModProjectileID.ChessSentryRippleProjectile,
                0,
                0,
                Projectile.owner
            );
            ChessboardEffProjRef.Set(chessboardEffProj);
        }

        protected override void GeneralAI()
        {
            Projectile KingProj = KingProjRef.Get();
            if(KingProj != null)
            {
                Projectile ChainProj = ChainProjRef.Get();
                if(ChainProj != null)
                {
                    ChainProj.Center = Projectile.Center;
                    ChainProj.ai[0] = KingProj.Center.X;
                    ChainProj.ai[1] = KingProj.Center.Y;
                }
            }
        }

        protected override void UpdatePieceAI()
        {
            // TODO: 收集同 owner 的象棋哨兵、绘制锁链、控制其他棋子移动等（逻辑分散在各棋子AI里，这里主要负责“指令来源+表现”）
            Projectile chessboardEffProj = ChessboardEffProjRef.Get();
            if (chessboardEffProj != null)
            {
                // 保持特效跟随；如果需要可在这里同步位置/缩放
                chessboardEffProj.Center = Projectile.Center + new Vector2(0, Projectile.height / 2);
            }
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            if(Projectile.velocity.X != 0f) Projectile.netUpdate = true;
            Projectile.velocity.X = 0f;
            return false;
        }

        public override void Kill(int timeLeft)
        {
            Projectile ChessboardEffProj = ChessboardEffProjRef.Get();
            if(ChessboardEffProj != null)
            {
                ChessboardEffProj.timeLeft = 0;
            }
            ChessboardEffProjRef.Clear();
        }
    }
}
