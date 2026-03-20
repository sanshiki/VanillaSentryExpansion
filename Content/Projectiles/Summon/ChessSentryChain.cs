using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Microsoft.Xna.Framework.Input;

using Microsoft.Xna.Framework.Graphics;
using SummonerExpansionMod;
using SummonerExpansionMod.Content.Buffs.Summon;
using SummonerExpansionMod.ModUtils;
using SummonerExpansionMod.Initialization;

namespace SummonerExpansionMod.Content.Projectiles.Summon
{
    public class ChessSentryChain : ModProjectile
    {
        public override string Texture => ModGlobal.MOD_TEXTURE_PATH + "Projectiles/ChessSentryChainKnot";
        private static Texture2D? ChainTexCache;

        // 节点/约束参数（来自 Scripts/chain_config.yaml）
        private const int NUM_SEGMENTS = 20; // 段数
        private const int NODE_COUNT = NUM_SEGMENTS + 1; // 节点数 = 段数 + 1
        private const float SEGMENT_LENGTH = 28f;

        private const float GRAVITY = 980f;     // 向下重力（像素/s^2）
        private const float DAMPING = 2f;       // 速度阻尼系数
        private const float DT = 1f / 60f;      // 时间步长（接近配置 dt: 0.016）
        private const int CONSTRAINT_ITERATIONS = 16;

        // 链条求解器：hinge 更像“铰链距离投影”（默认 hinge）
        private const bool USE_HINGE_SOLVER = true;

        private sealed class ChainSimState
        {
            public readonly Vector2[] Pos = new Vector2[NODE_COUNT];
            public readonly Vector2[] PrevPos = new Vector2[NODE_COUNT];
            // 对应 python: pinned_by_mouse / pinned_by_user
            public readonly bool[] PinnedByMouse = new bool[NODE_COUNT];
            public readonly bool[] PinnedByUser = new bool[NODE_COUNT];

            // LMB 拖拽
            public bool DraggingAnchor;
            public int DragIndex = -1; // 非 anchor 的拖拽节点索引

            // Alt+LMB 刷位移
            public bool BrushActive;
            public Vector2 BrushLastMouseWorld;

            // 中键施力
            public bool MiddleForceActiveInitialized;
            public Vector2 LastMiddleMouseWorld;

            // 鼠标边沿检测
            public bool PrevLeft;
            public bool PrevRight;
            public bool PrevMiddle;

            public bool Initialized;

            // 渲染顶点缓存：每段 2 个三角形 => 6 个顶点；总段数 = NODE_COUNT - 1
            // 用于减少 PreDraw 的每帧分配
            public readonly Vertex[] RenderTriangleListVerts = new Vertex[(NODE_COUNT - 1) * 6];
        }

        // 注意：ModProjectile 实例可能是单例/复用，不适合把节点状态直接存字段里。
        // 这里用 whoAmI => state 的方式跨 tick 保存节点位置（并在 Kill 时清理）。
        private static readonly Dictionary<int, ChainSimState> SimStates = new Dictionary<int, ChainSimState>();

        // 控制是否允许玩家鼠标交互（拖拽/钉住/刷位移/中键施力）。
        // 默认 false：ai[2] 未设置时为 0，从而禁用交互逻辑（仅影响输入，不影响链条物理/渲染）。
        private bool MouseInteractionEnabled => Projectile.ai[2] >= 0.5f;

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;

            Projectile.aiStyle = -1;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.damage = 0;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.netImportant = true;

            // 不先考虑贴图/Predraw，用 Dust 作为可视化即可
            Projectile.alpha = 255;

            // 给足调试可见时长（如后续会被其它棋子复用，可再改）
            Projectile.timeLeft = 60 * 60;
        }

        public override void AI()
        {
            bool endPinned = Projectile.ai[0] != 0f || Projectile.ai[1] != 0f;
            Vector2 startPos = Projectile.Center;
            Vector2 endPos = new Vector2(Projectile.ai[0], Projectile.ai[1]);

            if (!SimStates.TryGetValue(Projectile.whoAmI, out ChainSimState state))
            {
                state = new ChainSimState();
                SimStates[Projectile.whoAmI] = state;
            }

            if (!state.Initialized)
            {
                // 初始摆放：尽量让固定端之间是一条直线，减少初期误差。
                if (endPinned)
                {
                    for (int i = 0; i < NODE_COUNT; i++)
                    {
                        float t = i / (float)(NODE_COUNT - 1);
                        Vector2 p = Vector2.Lerp(startPos, endPos, t);
                        state.Pos[i] = p;
                        state.PrevPos[i] = p;
                    }
                }
                else
                {
                    for (int i = 0; i < NODE_COUNT; i++)
                    {
                        Vector2 p = startPos + new Vector2(0f, i * SEGMENT_LENGTH);
                        state.Pos[i] = p;
                        state.PrevPos[i] = p;
                    }
                }

                // 初始化交互：避免第一帧触发边沿
                state.PrevLeft = Main.mouseLeft;
                state.PrevRight = Main.mouseRight;
                state.PrevMiddle = Main.mouseMiddle;
                state.BrushActive = false;
                state.DraggingAnchor = false;
                state.DragIndex = -1;
                state.MiddleForceActiveInitialized = false;

                state.Initialized = true;
            }

            bool allowInput = MouseInteractionEnabled && Projectile.owner == Main.myPlayer && Main.netMode != NetmodeID.Server;
            Vector2 mouseWorld = allowInput ? Main.MouseWorld : Vector2.Zero;

            bool leftDown = Main.mouseLeft;
            bool rightDown = Main.mouseRight;
            bool middleDown = Main.mouseMiddle;

            bool leftDownEdge = allowInput && leftDown && !state.PrevLeft;
            bool leftUpEdge = allowInput && !leftDown && state.PrevLeft;
            bool rightDownEdge = allowInput && rightDown && !state.PrevRight;
            bool middleUpEdge = allowInput && !middleDown && state.PrevMiddle;

            bool ctrlDown = allowInput && (Main.keyState.IsKeyDown(Keys.LeftControl) || Main.keyState.IsKeyDown(Keys.RightControl));
            bool altDown = allowInput && (Main.keyState.IsKeyDown(Keys.LeftAlt) || Main.keyState.IsKeyDown(Keys.RightAlt));

            // ------------------ 输入：边沿触发 ------------------
            if (allowInput)
            {
                // 右键：钉住切换（不包含 anchor，对应 python toggle_pin）
                if (rightDownEdge)
                {
                    int idx = NearestNodeIndex(state, mouseWorld, 48f, includeAnchor: false);
                    if (idx >= 0)
                    {
                        state.PinnedByUser[idx] = !state.PinnedByUser[idx];
                        state.PrevPos[idx] = state.Pos[idx]; // 同步 prev，避免切换瞬间爆速度
                    }
                }

                // 左键按下：优先级 Alt > Ctrl+Anchor > 普通节点拖拽
                if (leftDownEdge)
                {
                    // 清理当前 LMB 拖拽/施加的 pinned_by_mouse
                    if (state.DraggingAnchor)
                    {
                        state.PinnedByMouse[0] = false;
                        state.DraggingAnchor = false;
                    }
                    if (state.DragIndex >= 0)
                    {
                        state.PinnedByMouse[state.DragIndex] = false;
                        state.DragIndex = -1;
                    }

                    state.BrushActive = false;

                    if (altDown)
                    {
                        state.BrushActive = true;
                        state.BrushLastMouseWorld = mouseWorld;
                    }
                    else if (ctrlDown && AnchorHit(state, mouseWorld, 56f))
                    {
                        state.DraggingAnchor = true;
                        state.PinnedByMouse[0] = true;
                        state.Pos[0] = mouseWorld;
                        state.PrevPos[0] = mouseWorld;
                    }
                    else
                    {
                        int idx = NearestNodeIndex(state, mouseWorld, 48f, includeAnchor: false);
                        if (idx >= 0)
                        {
                            state.DragIndex = idx;
                            state.PinnedByMouse[idx] = true;
                            state.Pos[idx] = mouseWorld;
                            state.PrevPos[idx] = mouseWorld;
                        }
                    }
                }

                // 左键抬起：结束拖拽/刷位移
                if (leftUpEdge)
                {
                    state.BrushActive = false;

                    if (state.DraggingAnchor)
                    {
                        state.PinnedByMouse[0] = false;
                        state.DraggingAnchor = false;
                    }
                    if (state.DragIndex >= 0)
                    {
                        state.PinnedByMouse[state.DragIndex] = false;
                        state.DragIndex = -1;
                    }
                }

                // 中键释放：重置施力上一帧鼠标位置
                if (middleUpEdge)
                {
                    state.MiddleForceActiveInitialized = false;
                }
            }

            // ------------------ 输入：持续状态更新 ------------------
            if (allowInput)
            {
                if (state.DraggingAnchor)
                {
                    state.Pos[0] = mouseWorld;
                    state.PrevPos[0] = mouseWorld;
                }
                else if (state.DragIndex >= 0)
                {
                    state.Pos[state.DragIndex] = mouseWorld;
                    state.PrevPos[state.DragIndex] = mouseWorld;
                }
                else if (state.BrushActive && leftDown && altDown)
                {
                    // Alt+LMB：刷范围内节点位置强行平移（对应 python apply_brush_translate）
                    Vector2 d = mouseWorld - state.BrushLastMouseWorld;
                    state.BrushLastMouseWorld = mouseWorld;

                    float r2 = 90f * 90f; // 对应 chain_config.yaml: mouse_brush_radius: 90
                    for (int i = 0; i < NODE_COUNT; i++)
                    {
                        if (IsFixedIndex(i, state, endPinned))
                            continue;

                        Vector2 p = state.Pos[i];
                        float dx = p.X - mouseWorld.X;
                        float dy = p.Y - mouseWorld.Y;
                        if (dx * dx + dy * dy > r2)
                            continue;

                        state.Pos[i] += d;
                        state.PrevPos[i] += d;
                    }
                }
            }

            // ------------------ 默认固定端同步 ------------------
            // anchor（node 0）：若没被用户拖拽/钉住，则跟随 Projectile.Center
            if (!state.PinnedByMouse[0] && !state.PinnedByUser[0])
            {
                state.Pos[0] = startPos;
                state.PrevPos[0] = startPos;
            }

            // endPinned（若外部通过 ai[0]/ai[1] 指定）：同理，若末端被用户拖拽/钉住则不覆盖
            int lastIndex = NODE_COUNT - 1;
            if (endPinned && !state.PinnedByMouse[lastIndex] && !state.PinnedByUser[lastIndex])
            {
                state.Pos[lastIndex] = endPos;
                state.PrevPos[lastIndex] = endPos;
            }

            // ------------------ Verlet 积分 ------------------
            float dampingFactor = Math.Max(0f, 1f - DAMPING * DT);
            float dt2 = DT * DT;

            // 中键施力：把“鼠标位移方向”转成节点施力加速度（对应 python 的 _mouse_acc）
            Vector2 mouseForceDir = Vector2.Zero;
            float mouseForceAmp = 0f;
            bool useMiddleForce = allowInput && middleDown;
            if (useMiddleForce)
            {
                if (!state.MiddleForceActiveInitialized)
                {
                    state.MiddleForceActiveInitialized = true;
                    state.LastMiddleMouseWorld = mouseWorld;
                }
                else
                {
                    Vector2 rel = mouseWorld - state.LastMiddleMouseWorld;
                    state.LastMiddleMouseWorld = mouseWorld;

                    float dl = rel.Length();
                    if (dl > 1e-6f)
                    {
                        mouseForceDir = rel / dl;
                        // python: amp = min(dl / 24.0, 2.5) * scale（scale 固定 1.0）
                        mouseForceAmp = Math.Min(dl / 24f, 2.5f);
                    }
                    else
                    {
                        mouseForceDir = Vector2.Zero;
                        mouseForceAmp = 0f;
                    }
                }
            }
            else if (allowInput)
            {
                state.MiddleForceActiveInitialized = false;
            }

            // 只更新非固定节点
            for (int i = 1; i < NODE_COUNT; i++)
            {
                if (IsFixedIndex(i, state, endPinned))
                    continue;

                Vector2 cur = state.Pos[i];
                Vector2 prev = state.PrevPos[i];
                Vector2 vel = (cur - prev) * dampingFactor;

                float ax = 0f;
                float ay = 0f;
                if (useMiddleForce && mouseForceAmp > 0f && mouseForceDir != Vector2.Zero)
                {
                    const float mouse_force_radius = 110f;
                    const float mouse_force_strength = 18000f;
                    const float mass = 1f;

                    float r2 = mouse_force_radius * mouse_force_radius;

                    float dx = cur.X - mouseWorld.X;
                    float dy = cur.Y - mouseWorld.Y;
                    float d2 = dx * dx + dy * dy;

                    if (d2 < r2)
                    {
                        float t = 1f - (d2 / r2);
                        float w = t * t;

                        float baseAccel = mouse_force_strength * mouseForceAmp;
                        float invM = 1f / Math.Max(mass, 1e-6f);

                        ax = mouseForceDir.X * baseAccel * w * invM;
                        ay = mouseForceDir.Y * baseAccel * w * invM;
                    }
                }

                Vector2 acc = new Vector2(ax, GRAVITY + ay);
                Vector2 next = cur + vel + acc * dt2;

                state.PrevPos[i] = cur;
                state.Pos[i] = next;
            }

            // ------------------ 约束求解（距离约束） ------------------
            if (USE_HINGE_SOLVER)
                SolveConstraintsHinge(state, endPinned);
            else
                SolveConstraintsPbd(state, endPinned);

            // 更新按键状态（用于下一帧边沿检测）
            if (allowInput)
            {
                state.PrevLeft = leftDown;
                state.PrevRight = rightDown;
                state.PrevMiddle = middleDown;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (!SimStates.TryGetValue(Projectile.whoAmI, out ChainSimState state) || !state.Initialized)
                return true;

            // 目标：每段一张贴图（局部 UV=0..1），但把所有段批量画成一次 Draw，减少渲染压力。
            const float chainWidth = 10f; // 链条带宽（世界单位）
            float halfW = chainWidth * 0.5f;

            ChainTexCache ??= ModContent.Request<Texture2D>(Texture).Value;
            Texture2D tex = ChainTexCache;

            Color drawColor = lightColor;
            SpriteBatch sb = Main.spriteBatch;
            GraphicsDevice gd = Main.graphics.GraphicsDevice;

            Vertex[] verts = state.RenderTriangleListVerts;

            int vertCursor = 0;
            for (int i = 0; i < NODE_COUNT - 1; i++)
            {
                Vector2 start = state.Pos[i];
                Vector2 end = state.Pos[i + 1];
                Vector2 dir = end - start;
                float len = dir.Length();
                if (len < 1e-6f)
                    len = 1e-6f;

                dir /= len;
                Vector2 perp = new Vector2(-dir.Y, dir.X);

                Vector2 leftStart = start - perp * halfW;
                Vector2 rightStart = start + perp * halfW;
                Vector2 leftEnd = end - perp * halfW;
                Vector2 rightEnd = end + perp * halfW;

                // Quad -> 2 triangles (TriangleList)
                // 贴图：X=左右宽度(0..1)，Y=段长度方向(0..1)
                // 三角形A：leftStart(0,0) -> leftEnd(0,1) -> rightStart(1,0)
                verts[vertCursor++] = new Vertex(leftStart - Main.screenPosition, new Vector3(0f, 0f, 1f), drawColor);
                verts[vertCursor++] = new Vertex(leftEnd - Main.screenPosition, new Vector3(0f, 1f, 1f), drawColor);
                verts[vertCursor++] = new Vertex(rightStart - Main.screenPosition, new Vector3(1f, 0f, 1f), drawColor);

                // 三角形B：rightStart(1,0) -> leftEnd(0,1) -> rightEnd(1,1)
                verts[vertCursor++] = new Vertex(rightStart - Main.screenPosition, new Vector3(1f, 0f, 1f), drawColor);
                verts[vertCursor++] = new Vertex(leftEnd - Main.screenPosition, new Vector3(0f, 1f, 1f), drawColor);
                verts[vertCursor++] = new Vertex(rightEnd - Main.screenPosition, new Vector3(1f, 1f, 1f), drawColor);
            }

            // 绘制：一次 DrawUserPrimitives(TriangleList)
            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.Additive,
                SamplerState.AnisotropicClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );
            gd.Textures[0] = tex;

            int primitiveCount = vertCursor / 3; // TriangleList: 每个 primitive = 3 vertices
            gd.DrawUserPrimitives(PrimitiveType.TriangleList, verts, 0, primitiveCount);

            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.AnisotropicClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );

            return false;
        }

        public override void Kill(int timeLeft)
        {
            SimStates.Remove(Projectile.whoAmI);
        }

        private static bool IsFixedIndex(int index, ChainSimState state, bool endPinned)
        {
            return index == 0
                || (endPinned && index == NODE_COUNT - 1)
                || state.PinnedByMouse[index]
                || state.PinnedByUser[index];
        }

        private static void SatisfyDistance(ChainSimState state, int indexA, int indexB, bool endPinned)
        {
            Vector2 a = state.Pos[indexA];
            Vector2 b = state.Pos[indexB];

            Vector2 delta = b - a;
            float dist = delta.Length();
            if (dist < 1e-8f)
                return;

            Vector2 n = delta / dist;
            float err = dist - SEGMENT_LENGTH;

            float wA = IsFixedIndex(indexA, state, endPinned) ? 0f : 1f;
            float wB = IsFixedIndex(indexB, state, endPinned) ? 0f : 1f;
            float w = wA + wB;
            if (w < 1e-8f)
                return;

            // 每次约束修正都把“误差”投影回距离约束
            Vector2 corr = n * (err / w);
            if (wA > 0f) state.Pos[indexA] += corr * wA;
            if (wB > 0f) state.Pos[indexB] -= corr * wB;
        }

        private static void SolveConstraintsPbd(ChainSimState state, bool endPinned)
        {
            for (int iter = 0; iter < CONSTRAINT_ITERATIONS; iter++)
            {
                for (int i = 0; i < NODE_COUNT - 1; i++)
                {
                    SatisfyDistance(state, i, i + 1, endPinned);
                }
            }
        }

        private static void SolveConstraintsHinge(ChainSimState state, bool endPinned)
        {
            // 距离投影（更像“刚体连杆 + 铰链”）：前向/后向两次扫描把相邻点距离拉回静长。
            for (int iter = 0; iter < CONSTRAINT_ITERATIONS; iter++)
            {
                // forward: i -> i+1
                for (int i = 0; i < NODE_COUNT - 1; i++)
                {
                    bool fixedA = IsFixedIndex(i, state, endPinned);
                    bool fixedB = IsFixedIndex(i + 1, state, endPinned);

                    if (fixedB && !fixedA)
                    {
                        Vector2 delta = state.Pos[i] - state.Pos[i + 1];
                        float dist = delta.Length();
                        if (dist >= 1e-8f)
                            state.Pos[i] = state.Pos[i + 1] + delta / dist * SEGMENT_LENGTH;
                    }
                    else if (fixedA && !fixedB)
                    {
                        Vector2 delta = state.Pos[i + 1] - state.Pos[i];
                        float dist = delta.Length();
                        if (dist >= 1e-8f)
                            state.Pos[i + 1] = state.Pos[i] + delta / dist * SEGMENT_LENGTH;
                    }
                    else
                    {
                        SatisfyDistance(state, i, i + 1, endPinned);
                    }
                }

                // backward: i <- i+1
                for (int i = NODE_COUNT - 2; i >= 0; i--)
                {
                    bool fixedA = IsFixedIndex(i, state, endPinned);
                    bool fixedB = IsFixedIndex(i + 1, state, endPinned);

                    if (fixedA && !fixedB)
                    {
                        Vector2 delta = state.Pos[i + 1] - state.Pos[i];
                        float dist = delta.Length();
                        if (dist >= 1e-8f)
                            state.Pos[i + 1] = state.Pos[i] + delta / dist * SEGMENT_LENGTH;
                    }
                    else if (fixedB && !fixedA)
                    {
                        Vector2 delta = state.Pos[i] - state.Pos[i + 1];
                        float dist = delta.Length();
                        if (dist >= 1e-8f)
                            state.Pos[i] = state.Pos[i + 1] + delta / dist * SEGMENT_LENGTH;
                    }
                    else
                    {
                        SatisfyDistance(state, i, i + 1, endPinned);
                    }
                }
            }
        }

        private static int NearestNodeIndex(ChainSimState state, Vector2 worldPos, float maxDist, bool includeAnchor)
        {
            float bestD2 = maxDist * maxDist;
            int bestIdx = -1;
            for (int i = 0; i < NODE_COUNT; i++)
            {
                if (!includeAnchor && i == 0)
                    continue;

                Vector2 p = state.Pos[i];
                float dx = p.X - worldPos.X;
                float dy = p.Y - worldPos.Y;
                float d2 = dx * dx + dy * dy;
                if (d2 <= bestD2)
                {
                    bestD2 = d2;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private static bool AnchorHit(ChainSimState state, Vector2 worldPos, float maxDist)
        {
            Vector2 p = state.Pos[0];
            float dx = p.X - worldPos.X;
            float dy = p.Y - worldPos.Y;
            return dx * dx + dy * dy <= maxDist * maxDist;
        }
    }
}