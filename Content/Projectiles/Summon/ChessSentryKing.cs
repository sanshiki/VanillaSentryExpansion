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
    public class ChessSentryKing : ChessSentryAbstract
    {
        public override string Texture => ModGlobal.MOD_TEXTURE_PATH + "Projectiles/ChessSentryKing";

        /* ------------------ variables ------------------ */
        private ProjectileReference ChessboardEffProjRef;

        public override ChessPieceKind Kind => ChessPieceKind.King;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.MinionSacrificable[Projectile.type] = true;
            ProjectileID.Sets.MinionTargettingFeature[Projectile.type] = true;
            Main.projFrames[Projectile.type] = 1;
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
