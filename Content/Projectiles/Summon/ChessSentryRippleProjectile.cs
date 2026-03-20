using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.IO;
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
    public class ChessSentryRippleProjectile : ModProjectile
    {
        public override string Texture => ModGlobal.MOD_TEXTURE_PATH + "Shaders/ChessboardEffectTexture";

        private float scale = 0.1f;   // 初始很小
        private float alpha = 1f;
        private const int TIME_LEFT = 180;

        public override void SetDefaults()
        {
            Projectile.width = 200;
            Projectile.height = 200;
            Projectile.timeLeft = Projectile.SentryLifeTime;

            Projectile.tileCollide = false;
            Projectile.penetrate = -1;
        }

        public override void AI()
        {
            // 扩散
            // scale += 0.07f;
            scale = (float)Math.Cos((float)Projectile.timeLeft / (float)TIME_LEFT * Math.PI * 2) * 0.3f + 0.4f;

            // 淡出
            // alpha = MathHelper.Lerp(0f, 1f, (float)Projectile.timeLeft / TIME_LEFT);
            // if (alpha < 0f)
            //     alpha = 0f;

            alpha = (float)Math.Cos((float)Projectile.timeLeft / (float)TIME_LEFT * Math.PI * 2) * 0.3f + 0.7f;

            // Main.NewText("scale: " + scale.ToString() + " alpha: " + alpha.ToString() + " ang: " + (float)Projectile.timeLeft / (float)TIME_LEFT * Math.PI * 2);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D mainTex = ModContent.Request<Texture2D>(Texture).Value;
            Texture2D maskTex = ModContent.Request<Texture2D>(ModGlobal.MOD_TEXTURE_PATH + "Shaders/RippleMaskV2").Value;
            Effect effect = ModContent.Request<Effect>("SummonerExpansionMod/Effects/RippleMask").Value;

            if(effect == null) return false;

            effect.Parameters["scale"]?.SetValue(scale);
            effect.Parameters["alphaMul"]?.SetValue(alpha);
            effect.Parameters["baseColor"]?.SetValue(new Vector4(99, 74, 187, 255)/255f);

            // 绑定遮罩纹理到 s1
            Main.graphics.GraphicsDevice.Textures[1] = maskTex;

            // ⚠️ 必须重新 Begin
            Main.spriteBatch.End();

            Main.spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.Additive,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                effect,
                Main.GameViewMatrix.TransformationMatrix
            );

            Vector2 drawPos = Projectile.Center - Main.screenPosition;

            Color c = new Color(99, 74, 187, 255);

            Main.spriteBatch.Draw(
                mainTex,
                drawPos,
                null,
                c,
                0f,
                mainTex.Size() / 2,
                1f,
                SpriteEffects.None,
                0f
            );

            // 恢复默认绘制
            Main.spriteBatch.End();

            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );

            return false;
        }
    }

    
}