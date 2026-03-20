using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Microsoft.Xna.Framework.Graphics;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;
using ReLogic.Content;
using Terraria;
using SummonerExpansionMod.Content.Projectiles.Summon;
using SummonerExpansionMod.Content.Buffs.Summon;

namespace SummonerExpansionMod.Initialization
{
    public class ShaderLoader
    {
        public static void LoadShader(Mod mod)
        {
            Asset<Effect> RippleMaskShader = mod.Assets.Request<Effect>("Effects/RippleMask");
            Asset<Effect> ExampleEffectShader = mod.Assets.Request<Effect>("Effects/ExampleEffect");
        }
    }
}