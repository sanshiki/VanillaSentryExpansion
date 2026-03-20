#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
disk_gradient_texture_generator.py

生成正方形黑白渐变实心圆纹理图：圆位于画布正中央，圆心区域全白，靠近边缘渐变至黑。

可控参数：
- 图像尺寸：正方形边长（像素）
- 圆半径：圆的外边界半径（像素）
- 渐变宽度：从“纯白内圈”到“黑色外缘”的径向宽度（像素）
  - 纯白内圈半径 = max(0, radius - gradient_width)
  - 在 [inner, radius] 区间内由白(255)线性衰减到黑(0)

依赖: Pillow (pip install Pillow)

使用示例:
  # 默认：256×256，半径 120，渐变宽度 40，输出到 Scripts/out_disk.png
  python Scripts/disk_gradient_texture_generator.py

  # 指定参数
  python Scripts/disk_gradient_texture_generator.py --size 512 --radius 220 --gradient-width 80 -o Assets/Textures/disk.png
"""

import argparse
import math
import os
import sys

try:
    from PIL import Image
except ImportError:
    print("请先安装 Pillow: pip install Pillow", file=sys.stderr)
    sys.exit(1)

WORKSPACE_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), os.pardir))


def generate_disk_gradient_texture(
    size: int,
    radius: float,
    gradient_width: float,
    output_path: str,
) -> None:
    """
    生成正方形黑底、中央白色实心圆（边缘渐变至黑）纹理图并保存。

    Args:
        size: 图像边长（像素），正方形。
        radius: 圆的外边界半径（像素）。
        gradient_width: 边缘渐变宽度（像素），从纯白内圈到黑色外缘的径向距离。
        output_path: 输出 PNG 路径。
    """
    if size <= 0:
        raise ValueError("size 需为正整数")
    if radius <= 0:
        raise ValueError("radius 需为正数")
    if gradient_width < 0:
        raise ValueError("gradient_width 需为非负数")

    cx = (size - 1) / 2.0
    cy = (size - 1) / 2.0

    outer = radius
    inner = max(0.0, outer - gradient_width)

    img = Image.new("L", (size, size), 0)  # 黑底
    pixels = img.load()

    for y in range(size):
        for x in range(size):
            dx = x - cx
            dy = y - cy
            d = math.sqrt(dx * dx + dy * dy)

            if d > outer:
                value = 0
            elif d <= inner or outer == inner:
                value = 255
            else:
                # 在 [inner, outer]：从白(255)线性衰减到黑(0)
                t = (d - inner) / (outer - inner)  # 0..1
                value = int(round(255 * (1.0 - t)))

            pixels[x, y] = value

    img.save(output_path, "PNG")
    print(
        f"已保存: {output_path} ({size}×{size}, 半径 {radius}, 渐变宽度 {gradient_width})"
    )


def main() -> None:
    default_output = os.path.join(WORKSPACE_ROOT, "Scripts", "out_disk.png")

    parser = argparse.ArgumentParser(
        description="生成正方形黑底、中央白色实心圆（边缘渐变至黑）纹理图",
    )
    parser.add_argument(
        "-s", "--size",
        type=int,
        default=256,
        metavar="N",
        help="图像边长/像素，正方形 (默认 256)",
    )
    parser.add_argument(
        "-r", "--radius",
        type=float,
        default=120.0,
        metavar="R",
        help="圆外边界半径/像素 (默认 120)",
    )
    parser.add_argument(
        "-g", "--gradient-width",
        type=float,
        default=40.0,
        metavar="W",
        help="边缘渐变宽度/像素 (默认 40；0 表示整圆纯白)",
    )
    parser.add_argument(
        "-o", "--output",
        default=default_output,
        help=f"输出 PNG 路径 (默认: {default_output})",
    )
    args = parser.parse_args()

    if args.size <= 0:
        print("错误: size 需为正整数", file=sys.stderr)
        sys.exit(1)
    if args.radius <= 0:
        print("错误: radius 需为正数", file=sys.stderr)
        sys.exit(1)
    if args.gradient_width < 0:
        print("错误: gradient_width 需为非负数", file=sys.stderr)
        sys.exit(1)

    out = os.path.normpath(
        os.path.join(WORKSPACE_ROOT, args.output)
        if not os.path.isabs(args.output)
        else args.output
    )
    os.makedirs(os.path.dirname(out) or ".", exist_ok=True)

    generate_disk_gradient_texture(
        size=args.size,
        radius=args.radius,
        gradient_width=args.gradient_width,
        output_path=out,
    )


if __name__ == "__main__":
    main()

