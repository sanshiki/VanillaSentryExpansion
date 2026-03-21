using Terraria.ModLoader.Config;
using System.ComponentModel;
using Microsoft.Xna.Framework;
using System;
using System.IO;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Terraria.Graphics.Shaders;

using Microsoft.Xna.Framework.Graphics;
using SummonerExpansionMod.Content.Buffs.Summon;
using SummonerExpansionMod.ModUtils;
using SummonerExpansionMod.Initialization;

namespace SummonerExpansionMod.ModUtils
{
    public class ModConfigManager : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ServerSide;
        
        [Label("$Mods.SummonerExpansionMod.Config.EnableSummonFatigue.Label")]
        [Tooltip("$Config.EnableSummonFatigue.Tooltip")]
        [DefaultValue(true)]
        public bool EnableSummonFatigue;

        [Label("$Config.EnableSentrySelfDamage.Label")]
        [Tooltip("$Config.EnableSentrySelfDamage.Tooltip")]
        [DefaultValue(true)]
        public bool EnableSentrySelfDamage;

        
    }
}