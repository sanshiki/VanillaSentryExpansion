using Microsoft.Xna.Framework;
using System;
using System.IO;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using SummonerExpansionMod.ModUtils;
using System.Collections.Generic;
using SummonerExpansionMod.Initialization;
namespace SummonerExpansionMod.Content.Projectiles.Summon
{
    public enum ChessPieceKind : byte
    {
        King = 0,
        Queen = 1,
        Rook = 2,
        Bishop = 3,
        Knight = 4,
        Pawn = 5,
    }

    public enum ChessMoveRule : byte
    {
        Free = 0,
        OrthogonalOnly = 1,
        DiagonalOnly = 2,
        KnightLike = 3,
        None = 255,
    }

    public static class ChessMoveRuleUtil
    {
        public static bool IsMoveAllowed(ChessMoveRule rule, Vector2 fromWorld, Vector2 toWorld, int slotSize)
        {
            float dx = toWorld.X - fromWorld.X;
            float dy = toWorld.Y - fromWorld.Y;

            // 量化到格子位移（允许浮点噪声）
            int gx = (int)Math.Round(dx / slotSize);
            int gy = (int)Math.Round(dy / slotSize);
            int ax = Math.Abs(gx);
            int ay = Math.Abs(gy);

            switch (rule)
            {
                case ChessMoveRule.Free:
                    return true;
                case ChessMoveRule.None:
                    return false;
                case ChessMoveRule.OrthogonalOnly:
                    return (gx == 0 && gy != 0) || (gy == 0 && gx != 0);
                case ChessMoveRule.DiagonalOnly:
                    return ax == ay && ax != 0;
                case ChessMoveRule.KnightLike:
                    return (ax == 1 && ay == 2) || (ax == 2 && ay == 1);
                default:
                    return false;
            }
        }
    }

    public class ChessSentryManager : ModSystem
    {
        // multiplayer net update: todo...
        public static Dictionary<int, SentryGroup> Groups = new();

        public override void OnWorldUnload() {
            Groups.Clear();
        }
    }

    public class SentryGroup
    {
        public List<ProjectileReference> SentryRefs = new();
    }

    public enum ChessSpawnState : byte
    {
        Falling = 0,
        Landed = 1,
        Recalling = 2,
    }

    public abstract class ChessSentryAbstract : ModProjectile
    {
        public const int SLOT_SIZE = 37;
        protected virtual float Gravity => 0.6f;
        protected virtual float MaxGravity => 20f;
        protected virtual bool UseSpawnFall => true;

        public abstract ChessPieceKind Kind { get; }
        protected virtual ChessMoveRule MoveRule => ChessMoveRule.Free;

        /// <summary>
        /// 逻辑是分散控制：每个棋子各自 AI 决策；“王控制”通过指令来源/链条表现来呈现。
        /// KingRef 仅用于表现或可选的命令校验，不要求强耦合。
        /// </summary>
        protected ProjectileReference KingRef;

        protected ChessSpawnState SpawnState = ChessSpawnState.Falling;
        protected float TargetGroundFootY;
        protected bool HasLandedOnce;

        protected int PendingMoveCommandId;
        protected Vector2? PendingMoveTarget;

        private float GetFootWorldY() => Projectile.Center.Y + Projectile.height;

        protected static float SnapXToSlotGrid(float worldX, int slotSize)
        {
            double x = worldX;
            double step = slotSize;
            return (float)(Math.Round(x / step + 1e-9) * step);
        }

        protected static float SnapYUpToSlotGrid(float worldY, int slotSize)
        {
            double y = worldY;
            double step = slotSize;
            return (float)(Math.Ceiling(y / step - 1e-9) * step);
        }

        protected void MoveFootTo(float targetFootY)
        {
            float footY = GetFootWorldY();
            Projectile.position.Y += targetFootY - footY;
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
            SpawnState = ChessSpawnState.Falling;
            HasLandedOnce = false;
            TargetGroundFootY = SnapYUpToSlotGrid(GetFootWorldY(), SLOT_SIZE) + SLOT_SIZE; // 目标落点：对齐后下移一格

            int groupID = Projectile.owner;
            if(!ChessSentryManager.Groups.TryGetValue(groupID, out SentryGroup group))
            {
                group = new SentryGroup();
                ChessSentryManager.Groups.Add(groupID, group);
            }
            group.SentryRefs.Add(new ProjectileReference(Projectile));
        }

        public override void AI()
        {
            UpdateSpawnAndLanding();
            GeneralAI();

            if (SpawnState == ChessSpawnState.Landed)
                UpdatePieceAI();
        }

        public override void Kill(int timeLeft)
        {
            if(ChessSentryManager.Groups.TryGetValue(Projectile.owner, out SentryGroup group))
            {
                group.SentryRefs.Remove(new ProjectileReference(Projectile));
            }
        }

        protected virtual void UpdateSpawnAndLanding()
        {
            if (!UseSpawnFall)
            {
                SpawnState = ChessSpawnState.Landed;
                return;
            }

            if (SpawnState != ChessSpawnState.Falling)
                return;

            Projectile.velocity.Y += Gravity;
            if (Projectile.velocity.Y > MaxGravity)
                Projectile.velocity.Y = MaxGravity;

            if (GetFootWorldY() >= TargetGroundFootY)
            {
                Projectile.velocity = Vector2.Zero;
                MoveFootTo(TargetGroundFootY);

                SpawnState = ChessSpawnState.Landed;
                if (!HasLandedOnce)
                {
                    HasLandedOnce = true;
                    Projectile.netUpdate = true;
                    OnFirstLand();
                }
            }
        }

        protected virtual void OnFirstLand() { }

        /// <summary>
        /// 子类自己的分散 AI（寻敌、攻击、移动等）。\n
        /// 基类只保证：落地与指令骨架。
        /// </summary>
        protected abstract void UpdatePieceAI();

        public void ReceiveMoveCommand(Vector2 targetWorldPos, int commandId, ProjectileReference kingRef = default)
        {
            PendingMoveCommandId = commandId;
            PendingMoveTarget = new Vector2(SnapXToSlotGrid(targetWorldPos.X, SLOT_SIZE), targetWorldPos.Y);
            if (kingRef.IsValid())
                KingRef = kingRef;

            Projectile.netUpdate = true;
        }

        public bool CanMoveTo(Vector2 targetWorldPos, out Vector2 snappedWorldPos)
        {
            snappedWorldPos = new Vector2(SnapXToSlotGrid(targetWorldPos.X, SLOT_SIZE), targetWorldPos.Y);
            return ChessMoveRuleUtil.IsMoveAllowed(MoveRule, Projectile.Center, snappedWorldPos, SLOT_SIZE);
        }

        protected virtual void GeneralAI()
        {
            // 默认不做任何“集中式”移动，只提供指令落点数据。
            // 子类可选择消费 PendingMoveTarget，例如：瞬移->重新 Falling->落地特效。
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            KingRef.SendExtraAI(writer);
            writer.Write((byte)SpawnState);
            writer.Write(TargetGroundFootY);
            writer.Write(HasLandedOnce);

            writer.Write(PendingMoveCommandId);
            writer.Write(PendingMoveTarget.HasValue);
            if (PendingMoveTarget.HasValue)
            {
                writer.Write(PendingMoveTarget.Value.X);
                writer.Write(PendingMoveTarget.Value.Y);
            }
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            KingRef.ReceiveExtraAI(reader);
            SpawnState = (ChessSpawnState)reader.ReadByte();
            TargetGroundFootY = reader.ReadSingle();
            HasLandedOnce = reader.ReadBoolean();

            PendingMoveCommandId = reader.ReadInt32();
            bool hasTarget = reader.ReadBoolean();
            if (hasTarget)
            {
                float x = reader.ReadSingle();
                float y = reader.ReadSingle();
                PendingMoveTarget = new Vector2(x, y);
            }
            else
            {
                PendingMoveTarget = null;
            }
        }
    }
}