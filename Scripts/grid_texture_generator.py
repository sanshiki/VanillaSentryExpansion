#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
grid_texture_generator.py

生成正方形黑白网格纹理图（黑底白线），可选圆形遮罩（圆心与图片中心重合，圆外为黑色）。

可控参数：
- 图像尺寸：正方形边长（像素）
- 网格密度：每条边上的格子数（如 8 表示 8×8 格子，共 9×9 条线）
- 白线宽度：网格线粗细（像素）
- 圆形遮罩：是否在网格上应用圆形遮罩（默认开启）

依赖: Pillow (pip install Pillow)

使用示例:
  # 默认：256×256，4×4 格子，线宽 1，带圆形遮罩，输出到 Scripts/out_grid.png
  python Scripts/grid_texture_generator.py

  # 指定参数
  python Scripts/grid_texture_generator.py --size 256 --density 15 --line-width 2 --falloff 2 -o Assets/Textures/grid.png

  # 不要圆形遮罩（仅网格）
  python Scripts/grid_texture_generator.py --no-circle
"""

import argparse
import os
import sys

try:
    from PIL import Image, ImageDraw
except ImportError:
    print("请先安装 Pillow: pip install Pillow", file=sys.stderr)
    sys.exit(1)

WORKSPACE_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), os.pardir))

# 黑底、白线
COLOR_BG = (0, 0, 0)
COLOR_LINE = (255, 255, 255)


def _apply_circular_mask(img: Image.Image) -> None:
    """
    在原图上应用圆形遮罩：圆心为图像中心，圆外像素改为黑色（就地修改）。

    Args:
        img: 正方形 RGB 图像，将被就地修改。
    """
    size = img.width
    cx = size / 2.0
    cy = size / 2.0
    r = size / 2.0
    r_sq = r * r
    px = img.load()
    for y in range(size):
        for x in range(size):
            if (x - cx) ** 2 + (y - cy) ** 2 > r_sq:
                px[x, y] = COLOR_BG


def _apply_radial_line_fade(img: Image.Image, falloff: float) -> None:
    """
    让白线颜色以图片中心为圆心做径向渐变：中心最亮，边缘为黑；支持调节渐变速度。
    仅对非背景像素（网格线）做灰度衰减，背景保持黑色。
    """
    if falloff <= 0:
        raise ValueError("falloff 必须为正数")

    size = img.width
    cx = size / 2.0
    cy = size / 2.0
    max_r = (2 ** 0.5) * size / 2.0  # 使用外接圆半径，使对角线角落也能渐变到 0
    px = img.load()
    for y in range(size):
        for x in range(size):
            if px[x, y] == COLOR_BG:
                continue
            dx = x - cx
            dy = y - cy
            dist = (dx * dx + dy * dy) ** 0.5
            t = max(0.0, min(1.0, 1.0 - dist / max_r))
            # 渐变速度控制：t^falloff
            t = t ** falloff
            v = int(round(255 * t))
            px[x, y] = (v, v, v)


def generate_grid_texture(
    size: int,
    density: int,
    line_width: int,
    output_path: str,
    circular_mask: bool = True,
    falloff: float = 1.0,
) -> None:
    """
    生成正方形黑底白线网格图并保存，可选圆形遮罩。

    Args:
        size: 图像边长（像素），正方形。
        density: 每条边上的格子数（会得到 (density+1) 条线）。
        line_width: 白线宽度（像素）。
        output_path: 输出 PNG 路径。
        circular_mask: 若为 True，在网格上应用圆形遮罩（圆心与图片中心重合，圆外为黑）。
        falloff: 渐变速度控制参数，>1 亮度更集中在中心，<1 渐变更平缓。
    """
    if size <= 0 or density <= 0 or line_width <= 0:
        raise ValueError("size、density、line_width 均需为正整数")

    img = Image.new("RGB", (size, size), COLOR_BG)
    draw = ImageDraw.Draw(img)

    def _line_positions(offset_cells: float) -> list[int]:
        """
        生成网格线像素位置列表。

        offset_cells:
            以“格子”为单位的偏移量。0 表示对齐到边界（包含 0 与 size-1），
            0.5 表示整体平移半个格子（适合 density 为奇数时让中心落在边线）。
        """
        span = size - 1
        pos_set: set[int] = set()
        for i in range(density + 1):
            p = (i + offset_cells) * span / density
            # 半格偏移时最后一条会超过 span：为了保持周期性，wrap 回来并去重
            if p > span:
                p -= span
            pos_set.add(int(round(p)))
        return sorted(pos_set)

    # 垂直线不偏移；水平线在 density 为奇数时整体下移半格，保证图片中心是格子边线
    x_positions = _line_positions(offset_cells=0.0)
    y_positions = _line_positions(offset_cells=0.5 if (density % 2 == 1) else 0.0)

    half = line_width // 2
    # 垂直线
    for x in x_positions:
        x1 = max(0, x - half)
        x2 = min(size, x - half + line_width)
        draw.rectangle([x1, 0, x2, size - 1], fill=COLOR_LINE)

    # 水平线
    for y in y_positions:
        y1 = max(0, y - half)
        y2 = min(size, y - half + line_width)
        draw.rectangle([0, y1, size - 1, y2], fill=COLOR_LINE)

    # 线条做径向渐变：中心最亮，边缘最暗，支持调节渐变速度
    _apply_radial_line_fade(img, falloff=falloff)

    if circular_mask:
        _apply_circular_mask(img)

    img.save(output_path, "PNG")
    mask_note = "，圆形遮罩" if circular_mask else ""
    print(f"已保存: {output_path} ({size}×{size}, {density}×{density} 格, 线宽 {line_width}px{mask_note})")


def main() -> None:
    default_output = os.path.join(WORKSPACE_ROOT, "Scripts", "out_grid.png")

    parser = argparse.ArgumentParser(
        description="生成正方形黑底白线网格纹理图",
    )
    parser.add_argument(
        "-s", "--size",
        type=int,
        default=256,
        metavar="N",
        help="图像边长（像素），正方形 (默认 256)",
    )
    parser.add_argument(
        "-d", "--density",
        type=int,
        default=4,
        metavar="N",
        help="每条边上的格子数，即 N×N 格 (默认 4)",
    )
    parser.add_argument(
        "-w", "--line-width",
        type=int,
        default=1,
        metavar="N",
        help="白线宽度/像素 (默认 1)",
    )
    parser.add_argument(
        "-o", "--output",
        default=default_output,
        help=f"输出 PNG 路径 (默认: {default_output})",
    )
    parser.add_argument(
        "--no-circle",
        action="store_true",
        help="不使用圆形遮罩，仅输出网格图",
    )
    parser.add_argument(
        "-f", "--falloff",
        type=float,
        default=1.0,
        metavar="K",
        help="径向渐变速度（>1 中心更亮更集中，<1 渐变更平缓，默认 1.0）",
    )
    args = parser.parse_args()

    if args.size <= 0 or args.density <= 0 or args.line_width <= 0:
        print("错误: size、density、line-width 均需为正整数", file=sys.stderr)
        sys.exit(1)

    out = os.path.normpath(
        os.path.join(WORKSPACE_ROOT, args.output) if not os.path.isabs(args.output) else args.output
    )
    os.makedirs(os.path.dirname(out) or ".", exist_ok=True)

    generate_grid_texture(
        size=args.size,
        density=args.density,
        line_width=args.line_width,
        output_path=out,
        circular_mask=not args.no_circle,
        falloff=args.falloff,
    )


if __name__ == "__main__":
    main()
