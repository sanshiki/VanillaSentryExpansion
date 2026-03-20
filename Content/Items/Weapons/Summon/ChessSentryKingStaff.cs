using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using System;

using SummonerExpansionMod.Content.Projectiles.Summon;
using SummonerExpansionMod.Initialization;
using SummonerExpansionMod.ModUtils;

namespace SummonerExpansionMod.Content.Items.Weapons.Summon
{
    /// <summary>
    /// 象棋哨兵·王 的法杖。贴图暂用 DummyStaff。
    /// </summary>
    public class ChessSentryKingStaff : ModItem
    {
        public override string Texture => ModGlobal.MOD_TEXTURE_PATH + "Items/DummyStaff";

        private static float SnapXToSlotGrid(float worldX, int slotSize)
        {
            double x = worldX;
            double step = slotSize;
            return (float)(Math.Round(x / step + 1e-9) * step);
        }

        public override void SetStaticDefaults()
        {
            ItemID.Sets.GamepadWholeScreenUseRange[Item.type] = true;
            ItemID.Sets.LockOnIgnoresCollision[Item.type] = true;
            ItemID.Sets.StaffMinionSlotsRequired[Type] = 1f;
        }

        public override void SetDefaults()
        {
            Item.damage = 0; // 王无伤害，仅作占位
            Item.knockBack = 0f;
            Item.mana = 10;
            Item.width = 32;
            Item.height = 32;
            Item.useTime = 36;
            Item.useAnimation = 36;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.value = Item.sellPrice(silver: 50);
            Item.rare = ItemRarityID.Blue;
            Item.UseSound = SoundID.Item77;

            Item.noMelee = true;
            Item.DamageType = DamageClass.Summon;
            Item.shoot = ModContent.ProjectileType<ChessSentryKing>();
        }

        public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
        {
            position = Main.MouseWorld;
            position.X = SnapXToSlotGrid(position.X, ChessSentryKing.SLOT_SIZE);
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            int existingCount = 0;
            if (ChessSentryManager.Groups.TryGetValue(player.whoAmI, out var group))
            {
                existingCount = group.SentryRefs.Count;
            }

            // 第一个召唤永远是 King；后续都是 Pawn。
            int spawnType = existingCount == 0
                ? ModContent.ProjectileType<ChessSentryKing>()
                : ModContent.ProjectileType<ChessSentryPawn>();

            var projectile = Projectile.NewProjectileDirect(source, position, velocity, spawnType, damage, knockback, player.whoAmI);
            projectile.originalDamage = Item.damage;
            player.UpdateMaxTurrets();
            return false;
        }
    }
}
