using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Localization;

using SummonerExpansionMod.Content.Projectiles.Summon;
using SummonerExpansionMod.Initialization;
using SummonerExpansionMod.Content.Players;

namespace SummonerExpansionMod.Content.Buffs.Summon
{
    public class SummonFatigueDebuff : ModBuff
    {
        public override string Texture => ModGlobal.VANILLA_BUFF_TEXTURE_PATH + BuffID.Electrified;

        public float fatigueLevel = 0f;
        public float fatigueMultiplier = 1f;

        public override void SetStaticDefaults()
        {
            Main.buffNoSave[Type] = true; // This buff won't save when you exit the world
            Main.buffNoTimeDisplay[Type] = true; // The time remaining won't display on this buff
            Main.debuff[Type] = true;    // 是负面效果
        }

        public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
        {
            Player player = Main.player[Main.myPlayer];
            fatigueLevel = player.GetModPlayer<SummonFatiguePlayer>().fatigueLevel;
            fatigueMultiplier = player.GetModPlayer<SummonFatiguePlayer>().fatigueMultiplier;

            string fatigueKey = fatigueLevel > 0.5f 
                ? "Mods.SummonerExpansionMod.Buffs.SummonFatigueDebuff.Exhausted"
                : "Mods.SummonerExpansionMod.Buffs.SummonFatigueDebuff.Tired";

            string fatigueText = Language.GetTextValue(fatigueKey);

            int damageReduction = (int)(100f * (1 - fatigueMultiplier));

            tip = Language.GetTextValue(
                "Mods.SummonerExpansionMod.Buffs.SummonFatigueDebuff.Description",
                fatigueText,
                damageReduction
            );
        }
    }
}