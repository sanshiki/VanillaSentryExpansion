#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
ring_gradient_texture_generator.py

生成正方形黑白渐变圆环纹理图：圆环位于画布正中央，沿径向由黑变白再变黑。

可控参数：
- 图像尺寸：正方形边长（像素）
- 圆环半径：圆环中心线的半径（像素），即环的“中间”到图像中心的距离
- 圆环宽度：环的径向厚度（像素），环的内外边界为 半径±宽度/2

依赖: Pillow (pip install Pillow)

使用示例:
  # 默认：256×256，半径 80，环宽 40，输出到 Scripts/out_ring.png
  python Scripts/ring_gradient_texture_generator.py

  # 指定参数
  python Scripts/ring_gradient_texture_generator.py --size 512 --radius 120 --width 60 -o Assets/Textures/ring.png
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


def generate_ring_gradient_texture(
    size: int,
    radius: float,
    width: float,
    output_path: str,
) -> None:
    """
    生成正方形黑底、中央渐变圆环（黑→白→黑）纹理图并保存。

    Args:
        size: 图像边长（像素），正方形。
        radius: 圆环中心线半径（像素）。
        width: 圆环径向厚度（像素），内外边界为 radius ± width/2。
        output_path: 输出 PNG 路径。
    """
    if size <= 0 or width <= 0:
        raise ValueError("size、width 需为正数；radius 可为 0 以上")

    cx = (size - 1) / 2.0
    cy = (size - 1) / 2.0
    inner = max(0.0, radius - width / 2.0)
    outer = radius + width / 2.0

    img = Image.new("L", (size, size), 0)  # 黑底
    pixels = img.load()

    for y in range(size):
        for x in range(size):
            dx = x - cx
            dy = y - cy
            d = math.sqrt(dx * dx + dy * dy)
            if d < inner or d > outer:
                value = 0
            else:
                # 在环内：t 从 0(内缘) 到 1(外缘)，黑→白→黑 即 t=0.5 最亮
                t = (d - inner) / (outer - inner) if outer > inner else 0.5
                # 线性：2*min(t, 1-t) 在 t=0.5 时为 1
                intensity = 2.0 * min(t, 1.0 - t)
                value = int(round(255 * intensity))

            pixels[x, y] = value

    img.save(output_path, "PNG")
    print(
        f"已保存: {output_path} ({size}×{size}, 半径 {radius}, 环宽 {width})"
    )


def main() -> None:
    default_output = os.path.join(WORKSPACE_ROOT, "Scripts", "out_ring.png")

    parser = argparse.ArgumentParser(
        description="生成正方形黑底、中央渐变圆环（黑→白→黑）纹理图",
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
        default=80.0,
        metavar="R",
        help="圆环中心线半径/像素 (默认 80)",
    )
    parser.add_argument(
        "-w", "--width",
        type=float,
        default=40.0,
        metavar="W",
        help="圆环径向宽度/像素 (默认 40)",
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
    if args.width <= 0:
        print("错误: width 需为正数", file=sys.stderr)
        sys.exit(1)
    if args.radius < 0 or (args.radius - args.width / 2) < 0:
        # 允许 radius - width/2 < 0，内缘会被 clamp 到 0
        pass

    out = os.path.normpath(
        os.path.join(WORKSPACE_ROOT, args.output)
        if not os.path.isabs(args.output)
        else args.output
    )
    os.makedirs(os.path.dirname(out) or ".", exist_ok=True)

    generate_ring_gradient_texture(
        size=args.size,
        radius=args.radius,
        width=args.width,
        output_path=out,
    )


if __name__ == "__main__":
    main()

'''
# 默认：256×256，半径 80，环宽 40
python Scripts/ring_gradient_texture_generator.py

# 自定义
python Scripts/ring_gradient_texture_generator.py --size 512 --radius 120 --width 60 -o Assets/Textures/ring.png

# 短选项
python Scripts/ring_gradient_texture_generator.py -s
 256 -r 100 -w 80
'''