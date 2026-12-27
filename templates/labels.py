#!/usr/bin/env python3
"""Generate the A4 portrait IBM RAK III label sheet on macOS.

The sheet is 300 dpi but its geometry is defined in millimetres.  The output
PDF therefore remains a true A4 page when printed at Actual Size / 100%.
"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


DPI = 300
PAGE_W_MM, PAGE_H_MM = 210.0, 297.0
# Latest side-by-side photos show the physical strip's parallel edge is about
# 1.04x the previous 192 mm blue frame (roughly 200 mm). Keep its confirmed
# height and bevel unchanged; the 8 mm length correction is independent.
TARGET_PARALLEL_EDGE_MM = 200.0
TARGET_STRIP_HEIGHT_MM = 13.0
TARGET_BEVEL_MM = 13.0
TARGET_OUTER_SPAN_MM = TARGET_PARALLEL_EDGE_MM + TARGET_BEVEL_MM

# The earlier photo calibration puts this print path at about 0.998×. Keep that
# measured factor; the latest overlay confirms height and angle, and corrects
# only the parallel long edge from 192 mm to about 200 mm.
PRINT_LONG_SCALE = 0.998
PRINT_HEIGHT_SCALE = 0.998
PARALLEL_EDGE_MM = TARGET_PARALLEL_EDGE_MM / PRINT_LONG_SCALE
STRIP_HEIGHT_MM = TARGET_STRIP_HEIGHT_MM / PRINT_HEIGHT_SCALE
BEVEL_MM = TARGET_BEVEL_MM / PRINT_LONG_SCALE
OUTER_SPAN_MM = PARALLEL_EDGE_MM + BEVEL_MM
CELL_COUNT = 8
SECTION_COLORS = [
    (25, 29, 36),
    (17, 112, 71),
    (255, 212, 69),
    (29, 64, 146),
    (187, 44, 52),
    (119, 61, 163),
    (139, 210, 241),
    (255, 255, 255),
]
SECTION_TEXT_COLORS = [
    (255, 255, 255), (255, 255, 255), (25, 25, 25), (255, 255, 255),
    (255, 255, 255), (255, 255, 255), (25, 25, 25), (25, 25, 25),
]
FONT_PATH = "/System/Library/Fonts/Supplemental/Arial Unicode.ttf"
ROOT = Path(__file__).resolve().parent.parent


def px(mm):
    return round(mm * DPI / 25.4)


def font(points, bold=False):
    face = Path("/System/Library/Fonts/STHeiti " + ("Medium" if bold else "Light") + ".ttc")
    return ImageFont.truetype(str(face) if face.exists() else FONT_PATH, round(points * DPI / 72.0))


def fit_font(text, max_width, start_pt=8.0, min_pt=5.0):
    size = start_pt
    while size >= min_pt:
        candidate = font(size, True)
        if candidate.getbbox(text)[2] <= max_width:
            return candidate
        size -= 0.25
    return font(min_pt)


def centered(draw, text, center_x, top_y, points, fill, bold=False):
    face = font(points, bold)
    box = draw.textbbox((0, 0), text, font=face, stroke_width=1 if bold else 0)
    x = round(center_x - (box[2] - box[0]) / 2)
    draw.text((x, top_y), text, font=face, fill=fill, stroke_width=1 if bold else 0)


def load_instruction_image():
    guide = Image.new("RGBA", (px(140), px(195)), "white")
    ink, blue = (25, 35, 54), (26, 80, 160)
    d = ImageDraw.Draw(guide)
    d.text((px(9), px(13)), "Rapid Access", fill=ink, font=font(19, True))
    d.text((px(9), px(25)), "IBM III / IIIe    ·    卷标安装指南", fill=blue, font=font(9))
    for i, (title, detail) in enumerate([
        ("核对比例", "量下方的标尺。两端间距应为 100 mm。"),
        ("沿外框裁剪", "保留两端的斜角，区块之间的分隔线留在纸上。"),
        ("顺时针旋转 90°", "将电子邮件键对准左端，等待键对准右端。"),
    ]):
        y = 42 + i * 28
        d.line((px(9), px(y), px(131), px(y)), fill=(202, 212, 226), width=3)
        d.text((px(9), px(y + 5)), title, font=font(11, True), fill=ink)
        d.text((px(9), px(y + 13)), detail, font=font(8), fill=ink)
    for i, color in enumerate(SECTION_COLORS):
        x = 10 + i * 14
        d.polygon([(px(x+6),px(128)),(px(x+20),px(128)),(px(x+14),px(134)),(px(x),px(134))],
                  fill=color, outline=ink, width=2)
    d.text((px(10),px(137)), "电子邮件", fill=ink, font=font(7))
    d.text((px(116),px(137)), "等待", fill=ink, font=font(7))
    d.text((px(10),px(174)), "老忘   /   github.com/guehie", fill=ink, font=font(7))
    return guide

def draw_strip(labels, color_variant=False):
    width, height = px(OUTER_SPAN_MM), px(STRIP_HEIGHT_MM)
    strip = Image.new("RGBA", (width + 2, height + 2), (255, 255, 255, 0))
    draw = ImageDraw.Draw(strip)
    mm = px
    # Calibrated source geometry prints as: 213 mm outer span, 13 mm high,
    # 13 mm bevel offset, and two 200 mm parallel edges. Each of 8 sections
    # is therefore 25 mm along either parallel edge.
    cell = PARALLEL_EDGE_MM / CELL_COUNT

    body = [(mm(BEVEL_MM), 0), (width, 0), (mm(PARALLEL_EDGE_MM), height), (0, height)]
    def top_div(index): return mm(BEVEL_MM + cell * index)
    def bottom_div(index): return mm(cell * index)

    draw.polygon(body, fill=(255, 255, 255, 255))
    if color_variant:
        for index, color in enumerate(SECTION_COLORS):
            section = [
                (top_div(index), 0), (top_div(index + 1), 0),
                (bottom_div(index + 1), height), (bottom_div(index), height),
            ]
            draw.polygon(section, fill=(*color, 255))
    else:
        left_dark = [(mm(BEVEL_MM), 0), (top_div(2), 0), (bottom_div(2), height), (0, height)]
        right_dark = [(top_div(6), 0), (width, 0), (mm(PARALLEL_EDGE_MM), height), (bottom_div(6), height)]
        draw.polygon(left_dark, fill=(64, 64, 64, 255))
        draw.polygon(right_dark, fill=(64, 64, 64, 255))

    for index in range(1, CELL_COUNT):
        top_x = top_div(index)
        bottom_x = bottom_div(index)
        draw.line((top_x, 0, bottom_x, height), fill=(102, 102, 102, 255), width=max(1, mm(0.15)))
    draw.line(body + [body[0]], fill=(0, 0, 0, 255), width=max(1, mm(0.25)), joint="curve")

    visible_height = mm(9.0)
    visible_top = round((height - visible_height) / 2)
    for index, label in enumerate(labels):
        center = BEVEL_MM / 2 + cell * (index + 0.5)
        content_width = mm(cell - 2.5)
        center_x = mm(center)
        face = fit_font(label, content_width)
        box = draw.textbbox((0, 0), label, font=face)
        x = round(center_x - (box[2] - box[0]) / 2)
        y = round(visible_top + (visible_height - (box[3] - box[1])) / 2 - box[1])
        if color_variant:
            ink = (*SECTION_TEXT_COLORS[index], 255)
        else:
            ink = (255, 255, 255, 255) if index < 2 or index >= 6 else (0, 0, 0, 255)
        draw.text((x, y), label, font=face, fill=ink)
    return strip


def draw_blank_comparator():
    """Calibrated target outline for overlaying the physical label."""
    width, height = px(OUTER_SPAN_MM), px(STRIP_HEIGHT_MM)
    strip = Image.new("RGBA", (width + 2, height + 2), (255, 255, 255, 0))
    draw = ImageDraw.Draw(strip)
    body = [
        (px(BEVEL_MM), 0), (width, 0),
        (px(PARALLEL_EDGE_MM), height), (0, height),
    ]
    draw.polygon(body, fill=(250, 252, 255, 255))
    draw.line(body + [body[0]], fill=(0, 70, 140, 255), width=max(1, px(0.35)), joint="curve")
    return strip


def draw_vertical_mm_ruler(draw, x_mm, y_mm, output_length_mm, source_per_output):
    x, y = px(x_mm), px(y_mm)
    length = px(output_length_mm * source_per_output)
    draw.line((x, y, x, y + length), fill=(45, 75, 115), width=max(1, px(0.25)))
    small = font(5.2)
    for mark in range(0, int(output_length_mm) + 1):
        tick = px(3.2 if mark % 10 == 0 else 1.4 if mark % 5 == 0 else 0.9)
        mark_y = y + px(mark * source_per_output)
        draw.line((x, mark_y, x + tick, mark_y), fill=(45, 75, 115), width=max(1, px(0.2)))
        if mark % 10 == 0 or mark == int(output_length_mm):
            label = str(mark)
            box = draw.textbbox((0, 0), label, font=small)
            draw.text((x - px(2) - (box[2] - box[0]), mark_y - (box[3] - box[1]) / 2), label, font=small, fill=(45, 75, 115))


def draw_horizontal_mm_ruler(draw, x_mm, y_mm, output_length_mm, source_per_output):
    x, y = px(x_mm), px(y_mm)
    length = px(output_length_mm * source_per_output)
    draw.line((x, y, x + length, y), fill=(45, 75, 115), width=max(1, px(0.25)))
    small = font(5.2)
    for mark in range(0, int(output_length_mm) + 1):
        tick = px(3.2 if mark % 5 == 0 else 1.2)
        mark_x = x + px(mark * source_per_output)
        draw.line((mark_x, y, mark_x, y + tick), fill=(45, 75, 115), width=max(1, px(0.2)))
        if mark in (0, int(output_length_mm)):
            label = str(mark)
            box = draw.textbbox((0, 0), label, font=small)
            draw.text((mark_x - (box[2] - box[0]) / 2, y - px(6)), label, font=small, fill=(45, 75, 115))


def draw_ruler(draw):
    source_per_output = 1.0 / PRINT_HEIGHT_SCALE
    x, y, length = px(53), px(260), px(100 * source_per_output)
    centered(draw, "打印比例校验：打印后下方刻度总长应为 100 mm", x + length / 2, px(197), 7.5, (70, 90, 130), True)
    draw.line((x, y, x + length, y), fill=(60, 60, 60), width=max(1, px(0.25)))
    for mark in range(0, 101, 5):
        tick_height = px(3 if mark % 10 == 0 else 1.6)
        draw.line((x + px(mark * source_per_output), y, x + px(mark * source_per_output), y + tick_height), fill=(60, 60, 60), width=max(1, px(0.25)))
    small = font(5.5)
    draw.text((x - px(1), y + px(3.5)), "0", font=small, fill=(90, 90, 90))
    end_width = draw.textbbox((0, 0), "100", font=small)[2]
    draw.text((x + length - end_width + px(1), y + px(3.5)), "100", font=small, fill=(90, 90, 90))
    centered(draw, "若实测不符 → 打印设置选「实际大小 / 100%」，不要选「适应页面 / 缩放以适合」", x + length / 2, y + px(9), 7, (150, 40, 40))


def draw_dimension_spec(draw, page_center):
    centered(
        draw,
        "成品尺寸（mm）：平行长边 200.0 × 2；高度 13.0；每端斜切偏移 13.0；角度 45°/135°",
        page_center, px(25), 6.3, (45, 75, 115), True,
    )
    centered(
        draw,
        "尖端外接总长 = 200.0 + 13.0 = 213.0 mm；8 区均分 = 200.0 ÷ 8 = 25.0 mm/区",
        page_center, px(32), 6.3, (45, 75, 115),
    )


def make_page(labels, color_variant=False):
    page = Image.new("RGB", (px(PAGE_W_MM), px(PAGE_H_MM)), "white")
    draw = ImageDraw.Draw(page)
    page_center = page.width / 2
    edition = "彩色 8 区版" if color_variant else "黑白标准版"
    centered(draw, f"IBM 快速存取键盘 III · 按键卷标（{edition}）", page_center, px(10), 13, "black", True)
    centered(draw, "打印时务必选择「实际大小 / 100%」，关闭「适应页面 / 缩放以适合」", page_center, px(18), 7.5, (178, 34, 34))
    draw_dimension_spec(draw, page_center)

    # Photo comparison corrects only the long dimension; height and 45-degree
    # bevel geometry remain at the already-confirmed 13 mm.
    vertical_strip = draw_strip(labels, color_variant).rotate(90, expand=True, resample=Image.Resampling.BICUBIC)
    page.paste(vertical_strip, (px(15), px(41)), vertical_strip)

    if color_variant:
        caption = "彩色安装顺序（剪后顺时针旋转，从电子邮件起）：黑、绿、黄、深蓝、红、紫、浅蓝、白；沿黑框裁剪"
    else:
        caption = "黑白标准版：平行长边 200.0 mm × 高 13.0 mm；尖端外接 213.0 mm；沿黑框裁剪"
    centered(draw, caption, page_center, px(283), 6.5, (100, 100, 100))

    instruction = load_instruction_image()
    max_w, max_h = px(140), px(195)
    scale = min(max_w / instruction.width, max_h / instruction.height)
    size = (round(instruction.width * scale), round(instruction.height * scale))
    instruction = instruction.resize(size, Image.Resampling.LANCZOS)
    left = px(53) + (max_w - size[0]) // 2
    top = px(37) + (max_h - size[1]) // 2
    page.paste(instruction, (left, top), instruction)
    draw_ruler(draw)
    return page


def make_calibration_page():
    """A4 page: exact blank frame, two rulers, and repeatable dimensions."""
    page = Image.new("RGB", (px(PAGE_W_MM), px(PAGE_H_MM)), "white")
    draw = ImageDraw.Draw(page)
    center = page.width / 2
    centered(draw, "IBM 键盘卷标 · 实物对比校准页", center, px(8), 14, "black", True)
    centered(draw, "打印时选「实际大小 / 100%」。把实物纸条直接压在蓝色空框上逐边比对。", center, px(20), 8, (178, 34, 34))

    frame_x, frame_y = 66, 46
    # 标尺最长刻度为 3.2 mm；让它们正好碰到蓝框，而非留出拍照时难以判断的空隙。
    ruler_major_tick_mm = 3.2
    blank = draw_blank_comparator().rotate(90, expand=True, resample=Image.Resampling.BICUBIC)
    page.paste(blank, (px(frame_x), px(frame_y)), blank)
    draw_vertical_mm_ruler(draw, frame_x - ruler_major_tick_mm, frame_y, TARGET_OUTER_SPAN_MM, 1.0 / PRINT_LONG_SCALE)
    draw_horizontal_mm_ruler(draw, frame_x, frame_y - ruler_major_tick_mm, TARGET_STRIP_HEIGHT_MM, 1.0 / PRINT_HEIGHT_SCALE)
    # Keep dimension captions clear of both the print instruction and the ruler ticks.
    centered(draw, "左尺：打印后外接总长 213 mm", px(118), px(30), 6.5, (45, 75, 115), True)
    centered(draw, "顶尺：打印后高度 13 mm", px(104), px(38), 5.5, (45, 75, 115), True)

    centered(draw, "蓝线框：平行长边 200.0 mm × 高 13.0 mm；斜切 13.0 mm/端；外接 213.0 mm；45°/135°", center, px(266), 7.3, (0, 70, 140), True)
    centered(draw, "对齐零刻度后，分别检查长边、宽度与斜角。打印选实际大小 / 100%。", center, px(277), 6.5, (80, 80, 80))
    centered(draw, "此页只用于尺寸校准，不裁剪、不贴标签。", center, px(285), 7.5, (80, 80, 80))
    return page


if __name__ == "__main__":
    load_instruction_image().save(ROOT / "windows" / "Guide.png")
    calibration = make_calibration_page()
    for labels, target in [
        ([], ROOT / "macOS" / "A4.pdf"),
        (["电子邮件", "浏览器", "日历", "笔记", "音乐", "截图", "计算器", "等待"],
         ROOT / "docs" / "downloads" / "Rapid-Access-A4.pdf"),
    ]:
        target.parent.mkdir(parents=True, exist_ok=True)
        make_page(labels).save(target, "PDF", resolution=DPI, save_all=True, quality=96,
                               append_images=[make_page(labels, True), calibration], title="Rapid Access · A4 卷标")
