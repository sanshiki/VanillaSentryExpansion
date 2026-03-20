"""
链条物理仿真：Verlet 积分 + 位置约束（PBD 距离约束）。
参考 cloth_sim_test.py 的 pygame / numpy / yaml 结构。
运行：在 Scripts 目录下 python chain_sim_test.py（或配置好路径后从项目根运行）。
"""

from __future__ import annotations

import os
import time
from pathlib import Path

import numpy as np
import pygame
import yaml


def _script_dir() -> Path:
    return Path(__file__).resolve().parent


def load_config(config_path: str | Path | None = None) -> dict:
    if config_path is None:
        config_path = _script_dir() / "chain_config.yaml"
    path = Path(config_path)
    if not path.is_file():
        raise FileNotFoundError(f"配置文件不存在: {path}")
    with open(path, "r", encoding="utf-8") as f:
        return yaml.safe_load(f)


class ChainNode:
    def __init__(
        self,
        position: np.ndarray | list[float],
        is_anchor: bool,
        gravity: float,
        damping: float,
        dt: float,
        mass: float,
    ):
        self.position = np.array(position, dtype=np.float64)
        self.prev_position = np.array(position, dtype=np.float64)
        self.is_anchor = is_anchor
        self.gravity = gravity
        self.damping = damping
        self.dt = dt
        self.mass = max(mass, 1e-6)
        self.velocity = np.zeros(2, dtype=np.float64)
        self.pinned_by_mouse = False
        self.pinned_by_user = False

    @property
    def is_fixed(self) -> bool:
        return self.is_anchor or self.pinned_by_mouse or self.pinned_by_user

    def verlet_integrate_extra_acc(self, ax: float, ay: float) -> None:
        if self.is_fixed:
            return
        acc = np.array([ax, self.gravity + ay], dtype=np.float64)
        vel = self.position - self.prev_position
        vel *= max(0.0, 1.0 - self.damping * self.dt)
        new_pos = self.position + vel + acc * self.dt * self.dt
        self.prev_position = self.position.copy()
        self.position = new_pos
        self.velocity = vel / max(self.dt, 1e-8)


def satisfy_distance(
    a: ChainNode, b: ChainNode, rest_length: float
) -> None:
    """PBD：将两点间距离约束为 rest_length。"""
    delta = b.position - a.position
    dist = float(np.linalg.norm(delta))
    if dist < 1e-8:
        return
    n = delta / dist
    err = dist - rest_length
    w_a = 0.0 if a.is_fixed else 1.0
    w_b = 0.0 if b.is_fixed else 1.0
    w = w_a + w_b
    if w < 1e-8:
        return
    corr = n * (err / w)
    if w_a > 0:
        a.position += corr * w_a
    if w_b > 0:
        b.position -= corr * w_b


class ChainSim:
    def __init__(self, config: dict):
        self.config = config
        self.segment_length = float(config["segment_length"])
        n = int(config["num_segments"]) + 1  # 节点数 = 段数 + 1
        w = int(config["window_width"])
        h = int(config["window_height"])
        ax = float(config.get("anchor_x", w / 2))
        ay = float(config.get("anchor_y", 80))

        self.gravity = float(config["gravity"])
        self.damping = float(config["damping"])
        self.dt = float(config["dt"])
        self.mass = float(config["mass"])
        self.iterations = int(config.get("constraint_iterations", 20))
        self.link_solver = str(config.get("link_solver", "hinge")).strip().lower()
        if self.link_solver not in ("pbd", "hinge"):
            self.link_solver = "hinge"

        self.mouse_force_radius = float(config.get("mouse_force_radius", 100))
        self.mouse_force_strength = float(config.get("mouse_force_strength", 40000.0))
        self.mouse_brush_radius = float(config.get("mouse_brush_radius", 85))

        self.nodes: list[ChainNode] = []
        for i in range(n):
            x = ax
            y = ay + i * self.segment_length
            self.nodes.append(
                ChainNode(
                    [x, y],
                    is_anchor=(i == 0),
                    gravity=self.gravity,
                    damping=self.damping,
                    dt=self.dt,
                    mass=self.mass,
                )
            )

        self.drag_index: int | None = None
        self.dragging_anchor = False
        self.brush_translate_active = False
        self._brush_last: tuple[float, float] | None = None
        # 本帧 / 本子步 鼠标施力（在 verlet 前清零，由主循环按子步写入）
        self._mouse_acc: list[np.ndarray] | None = None

    def _alloc_mouse_acc(self) -> None:
        n = len(self.nodes)
        if self._mouse_acc is None or len(self._mouse_acc) != n:
            self._mouse_acc = [np.zeros(2, dtype=np.float64) for _ in range(n)]

    def clear_mouse_acc(self) -> None:
        self._alloc_mouse_acc()
        for a in self._mouse_acc:
            a[:] = 0.0

    def add_mouse_force_brush(
        self,
        mx: float,
        my: float,
        dmx: float,
        dmy: float,
        scale: float,
    ) -> None:
        """中键拖动：沿鼠标位移方向对范围内节点施力（加速度进 Verlet，力幅与拖动量成正比）。"""
        self._alloc_mouse_acc()
        dl = float(np.hypot(dmx, dmy))
        if dl < 1e-6:
            return
        # 移动越快施力越大；参考位移约 24px 达基准强度，并封顶避免失控
        amp = min(dl / 24.0, 2.5) * scale
        base = self.mouse_force_strength * amp
        ux, uy = dmx / dl, dmy / dl
        r = max(self.mouse_force_radius, 1e-6)
        r2 = r * r
        for i, node in enumerate(self.nodes):
            if node.is_fixed:
                continue
            dx = node.position[0] - mx
            dy = node.position[1] - my
            d2 = dx * dx + dy * dy
            if d2 >= r2:
                continue
            t = 1.0 - (d2 / r2)
            w = t * t
            inv_m = 1.0 / node.mass
            self._mouse_acc[i][0] += ux * base * w * inv_m
            self._mouse_acc[i][1] += uy * base * w * inv_m

    def apply_brush_translate(self, mx: float, my: float, dmx: float, dmy: float) -> None:
        """Alt+左键：刷内节点位置强行加上鼠标位移。"""
        r2 = self.mouse_brush_radius * self.mouse_brush_radius
        for node in self.nodes:
            if node.is_fixed:
                continue
            dx = node.position[0] - mx
            dy = node.position[1] - my
            if dx * dx + dy * dy > r2:
                continue
            node.position[0] += dmx
            node.position[1] += dmy
            node.prev_position[0] += dmx
            node.prev_position[1] += dmy

    def _solve_constraints_pbd(self) -> None:
        for _ in range(self.iterations):
            for i in range(len(self.nodes) - 1):
                satisfy_distance(
                    self.nodes[i],
                    self.nodes[i + 1],
                    self.segment_length,
                )

    def _solve_constraints_hinge(self) -> None:
        """
        距离投影（更像“刚体连杆 + 铰链”）：
        通过前向/后向两次扫描把相邻点的距离快速拉回到静长。
        迭代次数越高越接近完全刚性。
        """
        nodes = self.nodes
        n = len(nodes)
        if n < 2:
            return

        for _ in range(self.iterations):
            # forward: i -> i+1
            for i in range(n - 1):
                a = nodes[i]
                b = nodes[i + 1]
                if b.is_fixed and not a.is_fixed:
                    # 以 b 为锚，把 a 拉回静长
                    delta = a.position - b.position
                    dist = float(np.linalg.norm(delta))
                    if dist >= 1e-8:
                        a.position = b.position + (delta / dist) * self.segment_length
                elif a.is_fixed and not b.is_fixed:
                    delta = b.position - a.position
                    dist = float(np.linalg.norm(delta))
                    if dist >= 1e-8:
                        b.position = a.position + (delta / dist) * self.segment_length
                else:
                    satisfy_distance(a, b, self.segment_length)

            # backward: i <- i+1
            for i in range(n - 2, -1, -1):
                a = nodes[i]
                b = nodes[i + 1]
                if a.is_fixed and not b.is_fixed:
                    delta = b.position - a.position
                    dist = float(np.linalg.norm(delta))
                    if dist >= 1e-8:
                        b.position = a.position + (delta / dist) * self.segment_length
                elif b.is_fixed and not a.is_fixed:
                    delta = a.position - b.position
                    dist = float(np.linalg.norm(delta))
                    if dist >= 1e-8:
                        a.position = b.position + (delta / dist) * self.segment_length
                else:
                    satisfy_distance(a, b, self.segment_length)

    def max_length_error(self) -> float:
        if len(self.nodes) < 2:
            return 0.0
        errs = []
        for i in range(len(self.nodes) - 1):
            d = float(np.linalg.norm(self.nodes[i + 1].position - self.nodes[i].position))
            errs.append(abs(d - self.segment_length))
        return float(max(errs)) if errs else 0.0

    def toggle_link_solver(self) -> None:
        self.link_solver = "pbd" if self.link_solver == "hinge" else "hinge"

    def step(self) -> None:
        for i, node in enumerate(self.nodes):
            ax = 0.0
            ay = 0.0
            if self._mouse_acc is not None and i < len(self._mouse_acc):
                ax = float(self._mouse_acc[i][0])
                ay = float(self._mouse_acc[i][1])
            node.verlet_integrate_extra_acc(ax, ay)
        if self.link_solver == "pbd":
            self._solve_constraints_pbd()
        else:
            self._solve_constraints_hinge()

    def set_anchor_screen(self, x: float, y: float) -> None:
        self.nodes[0].position[:] = [x, y]
        self.nodes[0].prev_position[:] = [x, y]

    def nearest_node_index(
        self, mx: float, my: float, max_dist: float, include_anchor: bool = False
    ) -> int | None:
        best = None
        best_d = max_dist * max_dist
        for i, node in enumerate(self.nodes):
            if node.is_anchor and not include_anchor:
                continue
            d = (node.position[0] - mx) ** 2 + (node.position[1] - my) ** 2
            if d < best_d:
                best_d = d
                best = i
        return best

    def anchor_hit(self, mx: float, my: float, max_dist: float = 56.0) -> bool:
        p = self.nodes[0].position
        d = (p[0] - mx) ** 2 + (p[1] - my) ** 2
        return d <= max_dist * max_dist

    def toggle_pin(self, mx: float, my: float) -> None:
        idx = self.nearest_node_index(mx, my, 48.0)
        if idx is None:
            return
        n = self.nodes[idx]
        n.pinned_by_user = not n.pinned_by_user
        # 切换固定状态时把 prev 同步，避免瞬间速度爆炸
        n.prev_position = n.position.copy()

    def begin_drag(self, mx: float, my: float) -> None:
        idx = self.nearest_node_index(mx, my, 48.0)
        if idx is not None:
            self.drag_index = idx
            self.nodes[idx].pinned_by_mouse = True
            self.nodes[idx].position[:] = [mx, my]
            self.nodes[idx].prev_position[:] = [mx, my]

    def drag_to(self, mx: float, my: float) -> None:
        if self.drag_index is None:
            return
        n = self.nodes[self.drag_index]
        n.position[:] = [mx, my]
        n.prev_position[:] = [mx, my]

    def end_drag(self) -> None:
        if self.drag_index is not None:
            self.nodes[self.drag_index].pinned_by_mouse = False
            self.drag_index = None


class ChainRenderer:
    def __init__(self, screen: pygame.Surface, config: dict):
        self.screen = screen
        self.bg = tuple(config["background_color"])
        self.node_color = tuple(config["node_color"])
        self.link_color = tuple(config["link_color"])
        self.anchor_color = tuple(config["anchor_color"])
        self.node_radius = int(config["node_radius"])
        self.line_width = int(config["line_width"])
        self._font = pygame.font.SysFont("consolas", 16)
        self._hud_text_color = (230, 235, 245)
        self._hud_bg = (0, 0, 0, 140)

    def _draw_hud(self, lines: list[str]) -> None:
        if not lines:
            return
        padding = 8
        line_gap = 2
        rendered = [self._font.render(s, True, self._hud_text_color) for s in lines]
        w = max(s.get_width() for s in rendered) + padding * 2
        h = (
            sum(s.get_height() for s in rendered)
            + line_gap * (len(rendered) - 1)
            + padding * 2
        )
        hud = pygame.Surface((w, h), pygame.SRCALPHA)
        hud.fill(self._hud_bg)
        y = padding
        for surf in rendered:
            hud.blit(surf, (padding, y))
            y += surf.get_height() + line_gap
        self.screen.blit(hud, (10, 10))

    def render(self, sim: ChainSim, hud_lines: list[str] | None = None) -> None:
        self.screen.fill(self.bg)
        nodes = sim.nodes
        for i in range(len(nodes) - 1):
            p0 = (int(nodes[i].position[0]), int(nodes[i].position[1]))
            p1 = (int(nodes[i + 1].position[0]), int(nodes[i + 1].position[1]))
            pygame.draw.line(self.screen, self.link_color, p0, p1, self.line_width)
        for i, node in enumerate(nodes):
            pos = (int(node.position[0]), int(node.position[1]))
            if node.is_anchor:
                c = self.anchor_color
            elif node.pinned_by_mouse:
                c = (120, 220, 255)
            elif node.pinned_by_user:
                c = (255, 215, 120)
            else:
                c = self.node_color
            pygame.draw.circle(self.screen, c, pos, self.node_radius)
        if hud_lines:
            self._draw_hud(hud_lines)
        pygame.display.flip()


def main() -> None:
    os.chdir(_script_dir())
    config = load_config()
    pygame.init()
    screen = pygame.display.set_mode(
        (config["window_width"], config["window_height"])
    )
    pygame.display.set_caption("链条物理仿真 - Chain Simulation")
    clock = pygame.time.Clock()
    sim = ChainSim(config)
    renderer = ChainRenderer(screen, config)

    mods = pygame.key.get_mods
    running = True
    while running:
        frame_t0 = time.perf_counter()
        mouse_force_rx = 0.0
        mouse_force_ry = 0.0
        for event in pygame.event.get():
            if event.type == pygame.QUIT:
                running = False
            elif event.type == pygame.KEYDOWN:
                if event.key == pygame.K_ESCAPE:
                    running = False
                elif event.key == pygame.K_r:
                    sim = ChainSim(config)
                elif event.key == pygame.K_h:
                    sim.toggle_link_solver()
            elif event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
                mx, my = event.pos
                ctrl = mods() & pygame.KMOD_CTRL
                alt = mods() & pygame.KMOD_ALT
                if alt:
                    sim.brush_translate_active = True
                    sim._brush_last = (float(mx), float(my))
                elif ctrl and sim.anchor_hit(mx, my):
                    sim.dragging_anchor = True
                else:
                    sim.begin_drag(mx, my)
            elif event.type == pygame.MOUSEBUTTONDOWN and event.button == 3:
                sim.toggle_pin(*event.pos)
            elif event.type == pygame.MOUSEBUTTONUP and event.button == 1:
                sim.dragging_anchor = False
                sim.brush_translate_active = False
                sim._brush_last = None
                sim.end_drag()
            elif event.type == pygame.MOUSEMOTION:
                mx, my = float(event.pos[0]), float(event.pos[1])
                if getattr(event, "buttons", (0, 0, 0))[1]:
                    mouse_force_rx += float(event.rel[0])
                    mouse_force_ry += float(event.rel[1])
                if sim.dragging_anchor:
                    sim.nodes[0].position[:] = [mx, my]
                    sim.nodes[0].prev_position[:] = [mx, my]
                elif sim.brush_translate_active and sim._brush_last is not None:
                    lx, ly = sim._brush_last
                    sim.apply_brush_translate(mx, my, mx - lx, my - ly)
                    sim._brush_last = (mx, my)
                elif sim.drag_index is not None:
                    sim.drag_to(mx, my)

        substeps = max(1, int(round((1.0 / max(config["fps"], 1)) / sim.dt)))
        physics_t0 = time.perf_counter()
        mx, my = pygame.mouse.get_pos()
        mdx = mouse_force_rx / substeps
        mdy = mouse_force_ry / substeps
        use_force = pygame.mouse.get_pressed()[1]
        for _ in range(substeps):
            sim.clear_mouse_acc()
            if use_force and (abs(mdx) > 1e-9 or abs(mdy) > 1e-9):
                sim.add_mouse_force_brush(float(mx), float(my), mdx, mdy, 1.0)
            sim.step()
        physics_ms = (time.perf_counter() - physics_t0) * 1000.0

        render_t0 = time.perf_counter()
        fps = float(clock.get_fps())
        pinned = sum(1 for n in sim.nodes if n.pinned_by_user)
        max_err = sim.max_length_error()
        hud_lines = [
            f"FPS: {fps:6.1f}  (target {int(config['fps'])})",
            f"frame: {(time.perf_counter() - frame_t0) * 1000.0:6.2f} ms",
            f"physics: {physics_ms:6.2f} ms  (substeps {substeps}, iters {sim.iterations})",
            f"render: {(time.perf_counter() - render_t0) * 1000.0:6.2f} ms",
            f"solver: {sim.link_solver}  max_err: {max_err:5.3f}px",
            f"nodes: {len(sim.nodes)}  pinned: {pinned}",
            "LMB拖节点 | Ctrl+LMB拖锚点 | Alt+LMB刷位移 | 中键拖施力 | 右键固定",
        ]
        renderer.render(sim, hud_lines=hud_lines)
        clock.tick(config["fps"])

    pygame.quit()


if __name__ == "__main__":
    main()
