#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# BambooMintKey - Vietnamese Telex Input Method Editor for Windows, macOS & Linux
# Copyright (c) 2026 Dương Gia Long and LMO contributors
# SPDX-License-Identifier: MIT
"""
Công cụ tải và tổng hợp dữ liệu mở 100% sạch bản quyền (JMdict, KANJIDIC2,
Vietnamese Wiktionary, CVDICT, CC-CEDICT, OpenCC JPShinjitai, Unicode Unihan,
và ja-vi-core.tsv), sinh âm Hán Việt + nghĩa tiếng Việt 4 lớp, xuất dicts/ja/ja-kana.tsv
và biên dịch sang định dạng nhị phân memory-mapped dicts/ja/ja-kana.bin (BMKJ v1).

Thiết kế theo: docs/2.Design/Phase14/014_05_Japanese_Dictionary_And_Vietnamese_Gloss_Design.md
"""

from __future__ import annotations

import argparse
import gzip
import io
import json
import re
import struct
import sys
import urllib.request
import xml.etree.ElementTree as ET
import zipfile
from collections import defaultdict
from pathlib import Path

JMDICT_URL = "http://ftp.edrdg.org/pub/Nihongo/JMdict_e.gz"
KANJIDIC2_URL = "http://www.edrdg.org/kanjidic/kanjidic2.xml.gz"
VIWIKT_URL = "https://kaikki.org/dictionary/downloads/vi/vi-extract.jsonl.gz"
OPENCC_JP_SHINJITAI_URL = "https://raw.githubusercontent.com/BYVoid/OpenCC/master/data/dictionary/JPShinjitaiCharacters.txt"
CVDICT_URL = "https://raw.githubusercontent.com/ph0ngp/CVDICT/main/CVDICT.u8"
CEDICT_URL = "https://www.mdbg.net/chinese/export/cedict/cedict_1_0_ts_utf-8_mdbg.txt.gz"
UNIHAN_URL = "https://www.unicode.org/Public/UCD/latest/ucd/Unihan.zip"
OPENCC_ST_CHARS_URL = "https://raw.githubusercontent.com/BYVoid/OpenCC/master/data/dictionary/STCharacters.txt"

CEDICT_LINE_RE = re.compile(r"^(\S+)\s+(\S+)\s+\[([^\]]+)\]\s+/(.+)/\s*$")
BRACKET_RE = re.compile(r"\[[^\]]*\]")
PAREN_RE = re.compile(r"\([^)]{1,60}\)")
WORD_TOKEN_RE = re.compile(r"[a-z]{3,}")
ASCII_ONLY_RE = re.compile(r"^[a-zA-Z0-9\s\-'’.,:;!?()]+$")

EN_STOPWORDS = {
    "the", "and", "for", "with", "from", "into", "onto", "upon", "about", "above", "below",
    "that", "this", "these", "those", "one", "ones", "someone", "something", "somebody",
    "person", "people", "thing", "things", "matter", "way", "act", "action", "state",
    "being", "make", "making", "made", "take", "taking", "get", "getting", "give", "giving",
    "have", "having", "use", "using", "used", "esp", "usu", "etc", "also", "see", "oft",
    "kind", "type", "form", "style", "manner", "place", "part", "side", "time",
}

VAGUE_PIVOT_WORDS = EN_STOPWORDS | {
    "run", "set", "put", "turn", "hold", "keep", "come", "go", "play", "work", "call",
    "point", "line", "right", "left", "good", "bad", "light", "hard", "soft", "clear",
    "free", "open", "close", "order", "case", "pass", "fall", "draw", "bear", "strike",
}

POS_FLAG_ICHIDAN = 1 << 0
POS_FLAG_GODAN_U = 1 << 1
POS_FLAG_GODAN_K = 1 << 2
POS_FLAG_GODAN_G = 1 << 3
POS_FLAG_GODAN_S = 1 << 4
POS_FLAG_GODAN_T = 1 << 5
POS_FLAG_GODAN_N = 1 << 6
POS_FLAG_GODAN_B = 1 << 7
POS_FLAG_GODAN_M = 1 << 8
POS_FLAG_GODAN_R = 1 << 9
POS_FLAG_SURU = 1 << 10
POS_FLAG_IRREG = 1 << 11
POS_FLAG_ADJ_I = 1 << 12
POS_FLAG_KATAKANA = 1 << 13


def katakana_to_hiragana(text: str) -> str:
    out = []
    for ch in text:
        cp = ord(ch)
        if 0x30A1 <= cp <= 0x30F6:
            out.append(chr(cp - 0x60))
        elif cp == 0x30FD:  # ヽ -> ゝ
            out.append("\u309D")
        elif cp == 0x30FE:  # ヾ -> ゞ
            out.append("\u309E")
        else:
            out.append(ch)
    return "".join(out)


def is_valid_hiragana_key(key: str) -> bool:
    if not key or len(key) > 24:
        return False
    for ch in key:
        cp = ord(ch)
        if not ((0x3041 <= cp <= 0x3096) or cp in (0x309D, 0x309E, 0x30FC)):
            return False
    return True


def is_katakana_surface(surface: str) -> bool:
    if not surface:
        return False
    for ch in surface:
        cp = ord(ch)
        if not ((0x30A1 <= cp <= 0x30FC) or cp == 0x3005):
            return False
    return True


def is_kanji_char(ch: str) -> bool:
    cp = ord(ch)
    return (
        cp == 0x3007
        or (0x3400 <= cp <= 0x4DBF)
        or (0x4E00 <= cp <= 0x9FFF)
        or (0x20000 <= cp <= 0x2A6DF)
    )


def has_any_kanji(surface: str) -> bool:
    return any(is_kanji_char(c) or c == "々" for c in surface)


def is_clean_japanese_surface(surface: str) -> bool:
    if not surface or len(surface) > 14:
        return False
    for ch in surface:
        cp = ord(ch)
        ok = (
            is_kanji_char(ch)
            or cp == 0x3005  # 々
            or (0x3041 <= cp <= 0x3096)
            or (0x30A1 <= cp <= 0x30FC)
        )
        if not ok:
            return False
    return True


def download_cached(url: str, cache_path: Path, label: str) -> Path:
    if cache_path.exists() and cache_path.stat().st_size > 1024:
        print(f"  [CACHE] Dùng lại {label}: {cache_path.name} ({cache_path.stat().st_size / 1024:.0f} KB)")
        return cache_path
    cache_path.parent.mkdir(parents=True, exist_ok=True)
    print(f"  [FETCH] Đang tải {label} từ {url} ...")
    req = urllib.request.Request(
        url,
        headers={"User-Agent": "BambooMintKey-DictBuilder/1.0 (+https://github.com/thatislg/BambooMintKey)"},
    )
    with urllib.request.urlopen(req, timeout=120) as resp:
        data = resp.read()
    if len(data) < 1024:
        raise RuntimeError(f"Dữ liệu tải về quá nhỏ ({len(data)} bytes): {url}")
    cache_path.write_bytes(data)
    print(f"  [OK] Đã lưu {cache_path.name} ({len(data) / 1024:.0f} KB)")
    return cache_path


def clean_vi_short(raw: str, max_chars: int = 36) -> str:
    s = BRACKET_RE.sub("", raw)
    s = s.replace("~", "").replace("\t", " ").replace("\n", " ").replace("\r", " ").strip()
    # Bỏ ngoặc đơn giải thích ở đầu nếu phía sau còn nghĩa
    s_no_lead_paren = re.sub(r"^\([^)]{1,45}\)\s*", "", s).strip()
    if s_no_lead_paren:
        s = s_no_lead_paren
    s = re.sub(r"\s+", " ", s).strip(" ;,.-/")
    if not s:
        return ""
    parts = [p.strip(" ,.") for p in re.split(r"[;/]", s) if p.strip(" ,.")]
    dedup = []
    for p in parts:
        low = p.lower()
        if any(low.startswith(x) for x in ("cl:", "lượng từ:", "xem ", "như ", "rōmaji", "romaji", "biến thể")):
            continue
        if low not in [d.lower() for d in dedup]:
            dedup.append(p)
        if len(dedup) >= 2:
            break
    if not dedup:
        return ""
    joined = "; ".join(dedup)
    if len(joined) <= max_chars:
        return joined
    cut = joined[: max_chars - 1]
    sp = cut.rfind(" ")
    if sp >= 12:
        cut = cut[:sp].rstrip(" ;,")
    return cut + "…"


def stem_en_token(tok: str) -> str:
    if len(tok) > 5 and tok.endswith("ing"):
        return tok[:-3]
    if len(tok) > 4 and tok.endswith("ies"):
        return tok[:-3] + "y"
    if len(tok) > 4 and tok.endswith("es"):
        return tok[:-2]
    if len(tok) > 3 and tok.endswith("s") and not tok.endswith("ss"):
        return tok[:-1]
    return tok


def extract_en_tokens(en_glosses: list[str]) -> set[str]:
    tokens: set[str] = set()
    for g in en_glosses:
        g_clean = PAREN_RE.sub(" ", g.lower())
        for m in WORD_TOKEN_RE.finditer(g_clean):
            w = m.group(0)
            if w not in EN_STOPWORDS:
                tokens.add(w)
                tokens.add(stem_en_token(w))
    return tokens


def load_unihan_and_shinjitai(unihan_zip: Path, jp_shinjitai_path: Path, st_chars_path: Path):
    hanviet: dict[str, str] = {}
    with zipfile.ZipFile(unihan_zip, "r") as zf:
        with zf.open("Unihan_Readings.txt") as fp:
            for raw_line in io.TextIOWrapper(fp, encoding="utf-8"):
                line = raw_line.strip()
                if not line or line.startswith("#") or "\tkVietnamese\t" not in line:
                    continue
                code_s, _, val = line.split("\t", 2)
                ch = chr(int(code_s[2:], 16))
                first_hv = val.split()[0].strip().lower()
                if first_hv and ch not in hanviet:
                    hanviet[ch] = first_hv

    # Unihan kVietnamese đôi khi xếp âm Nôm đứng trước âm Hán Việt theo thứ tự chữ cái (vd 強 -> "càng" trước "cường").
    # Ghi đè âm Hán Việt chuẩn cho các chữ Hán đa âm thông dụng nhất để hiển thị chuẩn mực.
    canonical_hv_overrides = {
        "一": "nhất", "二": "nhị", "三": "tam", "四": "tứ", "五": "ngũ",
        "六": "lục", "七": "thất", "八": "bát", "九": "cửu", "十": "thập",
        "百": "bách", "千": "thiên", "万": "vạn", "萬": "vạn", "円": "viên",
        "日": "nhật", "月": "nguyệt", "火": "hỏa", "水": "thủy", "木": "mộc",
        "金": "kim", "土": "thổ", "本": "bản", "人": "nhân", "大": "đại",
        "小": "tiểu", "中": "trung", "上": "thượng", "下": "hạ", "左": "tả",
        "右": "hữu", "前": "tiền", "後": "hậu", "外": "ngoại", "内": "nội",
        "国": "quốc", "國": "quốc", "語": "ngữ", "文": "văn", "字": "tự",
        "学": "học", "學": "học", "校": "hiệu", "生": "sinh", "先": "tiên",
        "強": "cường", "勉": "miễn", "仕": "sĩ", "事": "sự", "会": "hội",
        "會": "hội", "社": "xã", "員": "viên", "長": "trưởng", "間": "gian",
        "時": "thời", "分": "phân", "年": "niên", "今": "kim", "明": "minh",
        "休": "hưu", "行": "hành", "来": "lai", "來": "lai", "帰": "quy",
        "食": "thực", "飲": "ẩm", "見": "kiến", "聞": "văn", "書": "thư",
        "読": "độc", "讀": "độc", "話": "thoại", "買": "mãi", "売": "mại",
        "賣": "mại", "電": "điện", "気": "khí", "氣": "khí", "車": "xa",
        "駅": "dịch", "驛": "dịch", "道": "đạo", "空": "không", "港": "cảng",
        "新": "tân", "古": "cổ", "高": "cao", "安": "an", "多": "đa",
        "少": "thiểu", "良": "lương", "悪": "ác", "惡": "ác", "難": "nan",
        "易": "dịch", "手": "thủ", "紙": "chỉ", "丈": "trượng", "夫": "phu",
        "娘": "nương", "家": "gia", "族": "tộc", "父": "phụ", "母": "mẫu",
        "兄": "huynh", "姉": "tỷ", "弟": "đệ", "妹": "muội", "友": "hữu",
        "達": "đạt", "男": "nam", "女": "nữ", "子": "tử", "供": "cung",
        "店": "điếm", "病": "bệnh", "院": "viện", "銀": "ngân", "館": "quán",
        "宿": "túc", "京": "kinh", "東": "đông", "西": "tây", "南": "nam",
        "北": "bắc", "山": "sơn", "川": "xuyên", "海": "hải", "天": "thiên",
    }
    hanviet.update(canonical_hv_overrides)

    jp_to_trad: dict[str, str] = {}
    for line in jp_shinjitai_path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) >= 2:
            # Trong JPShinjitaiCharacters.txt của OpenCC: cột 0 là Kyujitai (Phồn) hoặc Shinjitai tùy chiều;
            # kiểm tra cả 2 chiều để luôn ánh xạ chữ Nhật Tân tự thể sang chữ có trong Unihan kVietnamese!
            c0 = cols[0].strip()
            for c1 in cols[1].split():
                c1 = c1.strip()
                if c0 and c1:
                    if c1 not in hanviet and c0 in hanviet:
                        jp_to_trad[c1] = c0
                    elif c0 not in hanviet and c1 in hanviet:
                        jp_to_trad[c0] = c1
                    # Luôn lưu ánh xạ sang Phồn thể để đối chiếu CC-CEDICT
                    jp_to_trad.setdefault(c1, c0)

    simp_to_trad: dict[str, str] = {}
    for line in st_chars_path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) >= 2:
            s_ch = cols[0].strip()
            t_ch = cols[1].split()[0].strip()
            if s_ch and t_ch:
                simp_to_trad[s_ch] = t_ch

    return hanviet, jp_to_trad, simp_to_trad


def build_han_viet(surface: str, hanviet: dict[str, str], jp_to_trad: dict[str, str], simp_to_trad: dict[str, str]) -> str:
    if not has_any_kanji(surface):
        return ""
    readings: list[str] = []
    last_hv: str | None = None
    for ch in surface:
        if ch == "々":
            if last_hv is None:
                return ""
            readings.append(last_hv)
        elif is_kanji_char(ch):
            hv = (
                hanviet.get(ch)
                or hanviet.get(jp_to_trad.get(ch, ""))
                or hanviet.get(simp_to_trad.get(ch, ""))
            )
            if not hv:
                # Gặp Hòa tự (Kokuji: 働, 込, 畑...) không có âm Hán Việt -> bỏ cả từ để tránh khuyết chữ
                return ""
            readings.append(hv)
            last_hv = hv
    if not readings:
        return ""
    return " ".join(readings)


def load_chinese_bridge(cvdict_path: Path, cedict_gz_path: Path):
    """
    Trả về dict[trad_or_simp_word] -> list[(en_tokens, vi_gloss)]
    """
    cv_by_pair: dict[tuple[str, str], list[str]] = defaultdict(list)
    for line in cvdict_path.read_text(encoding="utf-8", errors="replace").splitlines():
        m = CEDICT_LINE_RE.match(line.strip())
        if m:
            trad, simp, _, raw_vi = m.group(1), m.group(2), m.group(3), m.group(4)
            vi_g = clean_vi_short(raw_vi)
            if vi_g:
                cv_by_pair[(trad, simp)].append(vi_g)

    zh_bridge: dict[str, list[tuple[set[str], str]]] = defaultdict(list)
    with gzip.open(cedict_gz_path, "rt", encoding="utf-8", errors="replace") as gz_fp:
        for line in gz_fp:
            m = CEDICT_LINE_RE.match(line.strip())
            if not m:
                continue
            trad, simp, _, raw_en = m.group(1), m.group(2), m.group(3), m.group(4)
            vi_list = cv_by_pair.get((trad, simp))
            if not vi_list:
                continue
            en_toks = extract_en_tokens(raw_en.split("/"))
            if not en_toks:
                continue
            vi_best = vi_list[0]
            zh_bridge[trad].append((en_toks, vi_best))
            if simp != trad:
                zh_bridge[simp].append((en_toks, vi_best))

    return zh_bridge


def load_viwiktionary(viwikt_gz_path: Path):
    """
    Trích xuất từ vi-extract.jsonl.gz (CC BY-SA 4.0):
    1. ja_direct[surface] -> vi_gloss (6.8k mục Nhật->Việt)
    2. ja_reverse[surface] -> vi_gloss (1.1k cặp Việt->Nhật)
    3. en_pivot[en_lemma_lower] -> vi_gloss (133k mục Anh->Việt)
    """
    ja_direct: dict[str, str] = {}
    ja_reverse: dict[str, list[str]] = defaultdict(list)
    en_pivot: dict[str, str] = {}

    with gzip.open(viwikt_gz_path, "rt", encoding="utf-8", errors="replace") as fp:
        for line in fp:
            obj = json.loads(line)
            lc = obj.get("lang_code")
            w = (obj.get("word") or "").strip()
            if not w:
                continue

            if lc == "ja" and not ASCII_ONLY_RE.match(w) and is_clean_japanese_surface(w):
                raw_glosses = [
                    g.strip()
                    for s in (obj.get("senses") or [])
                    for g in (s.get("glosses") or [])
                    if g and "rōmaji" not in g.lower() and "romaji" not in g.lower()
                ]
                if raw_glosses:
                    cleaned = clean_vi_short("; ".join(raw_glosses[:2]))
                    if cleaned and w not in ja_direct:
                        ja_direct[w] = cleaned

            elif lc == "vi":
                for tr in (obj.get("translations") or []):
                    if tr.get("lang_code") == "ja":
                        ja_w = (tr.get("word") or "").strip()
                        if ja_w and is_clean_japanese_surface(ja_w) and len(ja_reverse[ja_w]) < 2:
                            if w not in ja_reverse[ja_w]:
                                ja_reverse[ja_w].append(w)

            elif lc == "en":
                w_low = w.lower()
                if w_low not in en_pivot and len(w_low) >= 3:
                    raw_glosses = [
                        g.strip()
                        for s in (obj.get("senses") or [])
                        for g in (s.get("glosses") or [])
                        if g
                    ]
                    if raw_glosses:
                        cleaned = clean_vi_short(raw_glosses[0], max_chars=32)
                        if cleaned and not ASCII_ONLY_RE.match(cleaned):
                            en_pivot[w_low] = cleaned

    ja_rev_merged = {k: clean_vi_short("; ".join(v)) for k, v in ja_reverse.items() if v}
    return ja_direct, ja_rev_merged, en_pivot


def load_core_tsv(core_tsv_path: Path):
    by_pair: dict[tuple[str, str], str] = {}
    by_surface: dict[str, str] = {}
    for line in core_tsv_path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) >= 3:
            hira = katakana_to_hiragana(cols[0].strip())
            surf = cols[1].strip()
            gloss = clean_vi_short(cols[2].strip())
            if hira and surf and gloss:
                by_pair[(hira, surf)] = gloss
                by_surface.setdefault(surf, gloss)
    return by_pair, by_surface


def compute_jmdict_priority_score(pri_tags: set[str]) -> tuple[int, bool]:
    if not pri_tags:
        return 22000, False
    best = 22000
    for tag in pri_tags:
        if tag.startswith("nf") and len(tag) == 4 and tag[2:].isdigit():
            rank = int(tag[2:])
            sc = 62000 - (rank - 1) * 450
            if sc > best:
                best = sc
        elif tag in ("ichi1", "spec1"):
            best = max(best, 57000)
        elif tag in ("news1", "gai1"):
            best = max(best, 53500)
        elif tag in ("ichi2", "news2", "spec2", "gai2"):
            best = max(best, 40000)
    return best, True


def map_pos_flags(pos_texts: list[str], surface: str) -> int:
    flags = 0
    for p in pos_texts:
        pl = p.lower()
        if "ichidan verb" in pl:
            flags |= POS_FLAG_ICHIDAN
        elif "godan verb" in pl:
            if "'u' ending" in pl:
                flags |= POS_FLAG_GODAN_U
            elif "'ku' ending" in pl:
                flags |= POS_FLAG_GODAN_K
            elif "'gu' ending" in pl:
                flags |= POS_FLAG_GODAN_G
            elif "'su' ending" in pl:
                flags |= POS_FLAG_GODAN_S
            elif "'tsu' ending" in pl:
                flags |= POS_FLAG_GODAN_T
            elif "'nu' ending" in pl:
                flags |= POS_FLAG_GODAN_N
            elif "'bu' ending" in pl:
                flags |= POS_FLAG_GODAN_B
            elif "'mu' ending" in pl:
                flags |= POS_FLAG_GODAN_M
            elif "'ru' ending" in pl:
                flags |= POS_FLAG_GODAN_R
            if "iku/yuku" in pl:
                flags |= POS_FLAG_IRREG
        if "suru verb" in pl or "takes the aux. verb suru" in pl:
            flags |= POS_FLAG_SURU
        if "kuru verb" in pl:
            flags |= POS_FLAG_IRREG
        if "adjective (keiyoushi)" in pl:
            flags |= POS_FLAG_ADJ_I
    if is_katakana_surface(surface):
        flags |= POS_FLAG_KATAKANA
    return flags


def resolve_vi_gloss(
    hira_key: str,
    surface: str,
    en_glosses: list[str],
    has_priority: bool,
    core_by_pair: dict[tuple[str, str], str],
    core_by_surface: dict[str, str],
    ja_direct: dict[str, str],
    ja_rev: dict[str, str],
    zh_bridge: dict[str, list[tuple[set[str], str]]],
    jp_to_trad: dict[str, str],
    en_pivot: dict[str, str],
) -> tuple[str, str]:
    # Lớp 1: Core tự biên soạn (MIT/CC0)
    g1 = core_by_pair.get((hira_key, surface))
    if g1:
        return g1, "core"

    # Lớp 2: Wiktionary tiếng Việt trực tiếp & dịch ngược (CC BY-SA 4.0)
    g2 = ja_direct.get(surface) or ja_rev.get(surface)
    if g2:
        return g2, "viwikt"

    # Lớp 3: Mượn nghĩa CVDICT có kiểm chéo tập token tiếng Anh JMdict(EN) ∩ CC-CEDICT(EN)
    if has_any_kanji(surface):
        trad_surface = "".join(jp_to_trad.get(c, c) for c in surface)
        en_toks = extract_en_tokens(en_glosses)
        if en_toks:
            for cand_form in (trad_surface, surface):
                for zh_en_toks, zh_vi_gloss in zh_bridge.get(cand_form, []):
                    if en_toks & zh_en_toks:
                        return zh_vi_gloss, "zh-check"

    # Lớp 4: Cầu nối từ đơn / Katakana ngoại lai qua viwiktionary en->vi (133k mục)
    is_kata = is_katakana_surface(surface)
    if (is_kata or has_priority) and en_glosses:
        for eg in en_glosses[:3]:
            eg_clean = PAREN_RE.sub("", eg).strip().lower()
            if eg_clean.startswith("to "):
                eg_clean = eg_clean[3:].strip()
            if not eg_clean or (not is_kata and eg_clean in VAGUE_PIVOT_WORDS):
                continue
            if eg_clean in en_pivot:
                return en_pivot[eg_clean], "en-pivot"

    # Fallback core theo bề mặt nếu từ không nhập nhằng cách đọc
    g_surf = core_by_surface.get(surface)
    if g_surf:
        return g_surf, "core"

    return "", ""


def build_tsv(
    ja_cache_dir: Path,
    zh_cache_dir: Path,
    core_tsv_path: Path,
    out_tsv: Path,
    out_license: Path,
    profile: str,
) -> None:
    print(f"=== [1/2] Tải và tổng hợp từ điển tiếng Nhật - Việt (profile={profile}) ===")
    jmdict_gz = download_cached(JMDICT_URL, ja_cache_dir / "JMdict_e.gz", "EDRDG JMdict_e (CC BY-SA 4.0)")
    kanjidic_gz = download_cached(KANJIDIC2_URL, ja_cache_dir / "kanjidic2.xml.gz", "EDRDG KANJIDIC2 (CC BY-SA 4.0)")
    viwikt_gz = download_cached(VIWIKT_URL, ja_cache_dir / "vi-extract.jsonl.gz", "Vietnamese Wiktionary (CC BY-SA 4.0)")
    jp_shin_path = download_cached(OPENCC_JP_SHINJITAI_URL, ja_cache_dir / "JPShinjitaiCharacters.txt", "OpenCC JPShinjitai (Apache-2.0)")

    cvdict_path = download_cached(CVDICT_URL, zh_cache_dir / "cvdict.u8", "CVDICT (CC BY-SA 4.0)")
    cedict_gz = download_cached(CEDICT_URL, zh_cache_dir / "cedict_ts.u8.gz", "CC-CEDICT (CC BY-SA 4.0)")
    unihan_zip = download_cached(UNIHAN_URL, zh_cache_dir / "Unihan.zip", "Unicode Unihan (Unicode v3)")
    st_chars_path = download_cached(OPENCC_ST_CHARS_URL, zh_cache_dir / "STCharacters.txt", "OpenCC STCharacters (Apache-2.0)")

    print("  [LOAD] Đang nạp Unihan, OpenCC, ja-vi-core, CVDICT và Wiktionary tiếng Việt ...")
    hanviet, jp_to_trad, simp_to_trad = load_unihan_and_shinjitai(unihan_zip, jp_shin_path, st_chars_path)
    core_by_pair, core_by_surface = load_core_tsv(core_tsv_path)
    zh_bridge = load_chinese_bridge(cvdict_path, cedict_gz)
    ja_direct, ja_rev, en_pivot = load_viwiktionary(viwikt_gz)
    print(
        f"  [INFO] Nguồn nghĩa Việt sẵn sàng: Core={len(core_by_pair):,}, "
        f"ViWikt(JA)={len(ja_direct):,}+{len(ja_rev):,}, ZhBridge={len(zh_bridge):,}, EnPivot={len(en_pivot):,}"
    )

    # Lưu bản ghi tốt nhất theo (hira_key, surface) -> (pos_flags, weight, han_viet, gloss_vi, gloss_src)
    best_records: dict[tuple[str, str], tuple[int, int, str, str, str]] = {}

    def upsert_record(
        hira_key: str,
        surface: str,
        pos_flags: int,
        weight: int,
        hv: str,
        gloss_vi: str,
        gloss_src: str,
    ) -> None:
        weight = max(1, min(65535, weight))
        k = (hira_key, surface)
        prev = best_records.get(k)
        if prev is None:
            best_records[k] = (pos_flags, weight, hv, gloss_vi, gloss_src)
        else:
            p_pos, p_w, p_hv, p_g, p_src = prev
            # Giữ nghĩa có nguồn ưu tiên cao hơn (core > viwikt > zh-check > en-pivot > "")
            rank_map = {"core": 4, "viwikt": 3, "zh-check": 2, "en-pivot": 1, "": 0}
            if rank_map.get(gloss_src, 0) > rank_map.get(p_src, 0):
                chosen_g, chosen_src = gloss_vi, gloss_src
            else:
                chosen_g, chosen_src = p_g, p_src
            best_records[k] = (p_pos | pos_flags, max(p_w, weight), p_hv or hv, chosen_g, chosen_src)

    # 1. Nạp trước toàn bộ mục cốt lõi từ ja-vi-core.tsv để đảm bảo 100% hiện diện với trọng số chuẩn
    for (hira_key, surf), gloss_vi in core_by_pair.items():
        if is_valid_hiragana_key(hira_key) and is_clean_japanese_surface(surf):
            hv = build_han_viet(surf, hanviet, jp_to_trad, simp_to_trad)
            p_flags = POS_FLAG_KATAKANA if is_katakana_surface(surf) else 0
            # Nếu là mặt chữ Kanji hiếm của từ thường viết Kana (vd 有難う) sẽ được JMdict điều chỉnh hoặc đặt vừa phải
            base_w = 60500
            upsert_record(hira_key, surf, p_flags, base_w, hv, gloss_vi, "core")

    # 2. Phân tích dòng chảy (iterparse) JMdict_e.gz để tiết kiệm RAM
    print("  [PARSE] Đang duyệt JMdict_e.gz ...")
    with gzip.open(jmdict_gz, "rb") as gz_fp:
        context = ET.iterparse(gz_fp, events=("end",))
        for _, elem in context:
            if elem.tag != "entry":
                continue

            # k_ele: [(keb, pri_set, is_rare_kanji)]
            k_eles: list[tuple[str, set[str], bool]] = []
            for ke in elem.findall("k_ele"):
                keb_el = ke.find("keb")
                if keb_el is None or not keb_el.text:
                    continue
                keb = keb_el.text.strip()
                pri = {p.text.strip() for p in ke.findall("ke_pri") if p.text}
                inf = {i.text or "" for i in ke.findall("ke_inf")}
                is_rare = any("rarely-used" in x.lower() or "out-dated" in x.lower() or "search-only" in x.lower() for x in inf)
                if any("search-only" in x.lower() for x in inf):
                    continue
                k_eles.append((keb, pri, is_rare))

            # r_ele: [(reb, hira_key, pri_set, restr_set, no_kanji)]
            r_eles: list[tuple[str, str, set[str], set[str], bool]] = []
            for re_el in elem.findall("r_ele"):
                reb_el = re_el.find("reb")
                if reb_el is None or not reb_el.text:
                    continue
                inf = {i.text or "" for i in re_el.findall("re_inf")}
                if any("search-only" in x.lower() or "out-dated" in x.lower() for x in inf):
                    continue
                reb = reb_el.text.strip()
                hira = katakana_to_hiragana(reb)
                if not is_valid_hiragana_key(hira):
                    continue
                pri = {p.text.strip() for p in re_el.findall("re_pri") if p.text}
                restr = {r.text.strip() for r in re_el.findall("re_restr") if r.text}
                nokanji = re_el.find("re_nokanji") is not None
                r_eles.append((reb, hira, pri, restr, nokanji))

            if not r_eles:
                elem.clear()
                continue

            pos_texts: list[str] = []
            en_glosses: list[str] = []
            is_uk = False
            is_obscure = False

            for sense in elem.findall("sense"):
                for pos_el in sense.findall("pos"):
                    if pos_el.text:
                        pos_texts.append(pos_el.text)
                for misc_el in sense.findall("misc"):
                    mt = (misc_el.text or "").lower()
                    if "usually written using kana alone" in mt:
                        is_uk = True
                    if "obscure term" in mt or "archaic" in mt or "obsolete" in mt:
                        is_obscure = True
                for gl_el in sense.findall("gloss"):
                    if gl_el.text:
                        en_glosses.append(gl_el.text.strip())

            if is_obscure and not k_eles:
                elem.clear()
                continue

            for reb, hira_key, r_pri, r_restr, nokanji in r_eles:
                # Nếu không có k_ele, hoặc re_nokanji, hoặc mang cờ uk -> xuất bản ghi bề mặt Kana (reb)
                if not k_eles or nokanji or is_uk:
                    if is_clean_japanese_surface(reb):
                        pri_score, has_pri = compute_jmdict_priority_score(r_pri)
                        gloss_vi, gloss_src = resolve_vi_gloss(
                            hira_key, reb, en_glosses, has_pri,
                            core_by_pair, core_by_surface, ja_direct, ja_rev, zh_bridge, jp_to_trad, en_pivot
                        )
                        if profile == "full" or has_pri or gloss_vi or len(hira_key) <= 5:
                            w_kana = pri_score + (3000 if is_uk else 0) + (1500 if gloss_vi else 0)
                            p_flags = map_pos_flags(pos_texts, reb)
                            upsert_record(hira_key, reb, p_flags, w_kana, "", gloss_vi, gloss_src)

                if not nokanji:
                    for keb, k_pri, is_rare_k in k_eles:
                        if r_restr and keb not in r_restr:
                            continue
                        if not is_clean_japanese_surface(keb):
                            continue
                        merged_pri = r_pri | k_pri
                        pri_score, has_pri = compute_jmdict_priority_score(merged_pri)
                        gloss_vi, gloss_src = resolve_vi_gloss(
                            hira_key, keb, en_glosses, has_pri,
                            core_by_pair, core_by_surface, ja_direct, ja_rev, zh_bridge, jp_to_trad, en_pivot
                        )
                        if profile == "standard" and not (has_pri or gloss_vi or len(hira_key) <= 4):
                            continue
                        hv = build_han_viet(keb, hanviet, jp_to_trad, simp_to_trad)
                        w_kanji = pri_score + (1500 if gloss_vi else 0)
                        if is_uk:
                            # Hạ mặt chữ Kanji Ateji/hiếm của từ thường viết bằng Kana (vd 有難う < ありがとう, 珈琲 < コーヒー)
                            w_kanji = int(pri_score * 0.54)
                        elif is_rare_k:
                            w_kanji = int(w_kanji * 0.45)
                        p_flags = map_pos_flags(pos_texts, keb)
                        upsert_record(hira_key, keb, p_flags, w_kanji, hv, gloss_vi, gloss_src)

            elem.clear()

    # 3. Bổ sung chữ Kanji đơn có tần suất báo chí (freq) hoặc Jouyou từ KANJIDIC2
    print("  [PARSE] Đang đọc KANJIDIC2 ...")
    with gzip.open(kanjidic_gz, "rb") as gz_fp:
        context = ET.iterparse(gz_fp, events=("end",))
        for _, elem in context:
            if elem.tag != "character":
                continue
            lit_el = elem.find("literal")
            if lit_el is None or not lit_el.text:
                elem.clear()
                continue
            kanji = lit_el.text.strip()
            if not is_kanji_char(kanji):
                elem.clear()
                continue

            misc_el = elem.find("misc")
            freq_val: int | None = None
            grade_val: int | None = None
            if misc_el is not None:
                f_el = misc_el.find("freq")
                if f_el is not None and f_el.text and f_el.text.isdigit():
                    freq_val = int(f_el.text)
                g_el = misc_el.find("grade")
                if g_el is not None and g_el.text and g_el.text.isdigit():
                    grade_val = int(g_el.text)

            if profile == "standard" and freq_val is None and grade_val is None:
                elem.clear()
                continue

            rmgroup = elem.find("./reading_meaning/rmgroup")
            if rmgroup is None:
                elem.clear()
                continue

            en_meanings = [
                m.text.strip()
                for m in rmgroup.findall("meaning")
                if m.text and not m.attrib.get("m_lang")
            ]
            readings_hira: list[str] = []
            for r_el in rmgroup.findall("reading"):
                rtype = r_el.attrib.get("r_type")
                if rtype in ("ja_on", "ja_kun") and r_el.text:
                    # Với âm Kun có dấu chấm okurigana (vd "た.べる", "-づ.く"): chỉ lấy các âm không có hậu tố
                    raw_r = r_el.text.strip()
                    if "." in raw_r or "-" in raw_r:
                        continue
                    h = katakana_to_hiragana(raw_r)
                    if is_valid_hiragana_key(h) and h not in readings_hira:
                        readings_hira.append(h)

            if readings_hira:
                hv = build_han_viet(kanji, hanviet, jp_to_trad, simp_to_trad)
                base_w = (50000 - freq_val * 12) if freq_val is not None else 24000
                for idx, h_key in enumerate(readings_hira[:3]):
                    gloss_vi, gloss_src = resolve_vi_gloss(
                        h_key, kanji, en_meanings, freq_val is not None,
                        core_by_pair, core_by_surface, ja_direct, ja_rev, zh_bridge, jp_to_trad, en_pivot
                    )
                    w_adj = int(base_w * (0.88 ** idx))
                    upsert_record(h_key, kanji, 0, w_adj, hv, gloss_vi, gloss_src)

            elem.clear()

    # Sắp xếp chuẩn theo thứ tự byte UTF-8 của khóa Hiragana tăng dần, sau đó weight giảm dần
    rows: list[tuple[str, str, int, int, str, str, str]] = [
        (h_key, surf, p_flags, w, hv, g_vi, g_src)
        for (h_key, surf), (p_flags, w, hv, g_vi, g_src) in best_records.items()
    ]
    rows.sort(key=lambda r: (r[0].encode("utf-8"), -r[3], r[1]))

    src_counts: dict[str, int] = defaultdict(int)
    hv_count = 0
    for _, _, _, _, hv, g_vi, g_src in rows:
        if hv:
            hv_count += 1
        if g_vi:
            src_counts[g_src] += 1

    out_tsv.parent.mkdir(parents=True, exist_ok=True)
    with out_tsv.open("w", encoding="utf-8", newline="\n") as fp:
        fp.write("# BambooMintKey Japanese-Vietnamese Kana-Kanji Dictionary v1\n")
        fp.write("# License: Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)\n")
        fp.write("# Sources: EDRDG JMdict & KANJIDIC2, Vietnamese Wiktionary, CVDICT, CC-CEDICT, OpenCC, Unihan, BambooMintKey Core\n")
        fp.write("# Columns: reading_hiragana<TAB>surface<TAB>pos_flags<TAB>weight<TAB>han_viet<TAB>gloss_vi<TAB>gloss_src\n")
        for h_key, surf, p_flags, w, hv, g_vi, g_src in rows:
            fp.write(f"{h_key}\t{surf}\t{p_flags}\t{w}\t{hv}\t{g_vi}\t{g_src}\n")

    license_text = """BambooMintKey Japanese–Vietnamese Kana–Kanji Dictionary Data (`dicts/ja/`)
==========================================================================

License: Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)
License URL: https://creativecommons.org/licenses/by-sa/4.0/

IMPORTANT NOTE ON SEPARATION OF WORKS:
This directory (`dicts/ja/`) contains standalone lexical data files distributed
independently alongside the BambooMintKey software. While BambooMintKey's source
code and executable binaries are licensed under the MIT License, the dictionary
data files in this folder (`ja-kana.tsv`, `ja-kana.bin`) are derivative database
works licensed under CC BY-SA 4.0.

Attribution of Upstream Open Data Sources:
------------------------------------------
1. JMdict and KANJIDIC2 Dictionary Files
   - Copyright: The Electronic Dictionary Research and Development Group (EDRDG)
   - Official Site & Licence Notice: https://www.edrdg.org/edrdg/licence.html
   - License: CC BY-SA 4.0

2. Vietnamese Wiktionary (`vi.wiktionary.org` via Kaikki.org / Wiktextract)
   - Authors: Wiktionary contributors & Tatu Ylonen (Wiktextract)
   - Source: https://vi.wiktionary.org/ / https://kaikki.org/
   - License: CC BY-SA 4.0

3. CVDICT & CC-CEDICT (Cross-checked Sino-Japanese lexical glosses)
   - CVDICT Author: Phong Phan (https://github.com/ph0ngp/CVDICT) — CC BY-SA 4.0
   - CC-CEDICT Maintainer: MDBG (https://www.mdbg.net/chinese/dictionary?page=cc-cedict) — CC BY-SA 4.0

4. OpenCC (`JPShinjitaiCharacters.txt`) & Unicode Unihan (`kVietnamese`)
   - OpenCC: Carbo Kuo / BYVoid and contributors (https://github.com/BYVoid/OpenCC) — Apache License 2.0
   - Unicode Unihan: Copyright (c) 1991-2026 Unicode, Inc. — Unicode License v3

5. BambooMintKey Core Japanese–Vietnamese Vocabulary (`dicts/ja/ja-vi-core.tsv`)
   - Copyright (c) 2026 Dương Gia Long and LMO contributors — MIT / CC0
"""
    out_license.write_text(license_text, encoding="utf-8", newline="\n")

    with_gloss = sum(src_counts.values())
    print(
        f"  [DONE] Đã ghi {len(rows):,} mục vào {out_tsv} ({out_tsv.stat().st_size / (1024 * 1024):.2f} MB).\n"
        f"         - Có Âm Hán Việt: {hv_count:,} mục\n"
        f"         - Có Nghĩa tiếng Việt: {with_gloss:,} mục {dict(src_counts)}"
    )


def compile_binary(in_tsv: Path, out_bin: Path) -> None:
    print(f"=== [2/2] Biên dịch nhị phân BMKJ v1: {in_tsv} -> {out_bin} ===")
    groups: list[tuple[str, list[tuple[str, int, int, str]]]] = []
    cur_key: str | None = None
    cur_list: list[tuple[str, int, int, str]] = []

    with in_tsv.open("r", encoding="utf-8") as fp:
        for raw_line in fp:
            line = raw_line.rstrip("\r\n")
            if not line or line.startswith("#"):
                continue
            cols = line.split("\t")
            if len(cols) < 6:
                continue
            h_key = cols[0]
            surf = cols[1]
            p_flags = int(cols[2])
            weight = int(cols[3])
            hv = cols[4]
            gloss_vi = cols[5]

            combined_gloss = f"{hv}\x1f{gloss_vi}" if hv else gloss_vi

            if h_key != cur_key:
                if cur_key is not None:
                    groups.append((cur_key, cur_list))
                cur_key = h_key
                cur_list = []
            cur_list.append((surf, p_flags, weight, combined_gloss))

    if cur_key is not None:
        groups.append((cur_key, cur_list))

    for i in range(1, len(groups)):
        if groups[i - 1][0].encode("utf-8") >= groups[i][0].encode("utf-8"):
            raise ValueError(f"Khóa UTF-8 chưa sắp chuẩn tại: {groups[i - 1][0]} vs {groups[i][0]}")

    pool = bytearray()
    raw_key_offsets: dict[str, tuple[int, int]] = {}
    len_prefixed_offsets: dict[str, int] = {}

    def intern_key_utf8(s: str) -> tuple[int, int]:
        existing = raw_key_offsets.get(s)
        if existing is not None:
            return existing
        b = s.encode("utf-8")
        if len(b) > 255:
            raise ValueError(f"Khóa Hiragana quá dài (>255B): {s}")
        off = len(pool)
        pool.extend(b)
        raw_key_offsets[s] = (off, len(b))
        return off, len(b)

    def intern_len_prefixed(s: str) -> int:
        if not s:
            return 0xFFFFFFFF
        existing = len_prefixed_offsets.get(s)
        if existing is not None:
            return existing
        b = s.encode("utf-8")
        if len(b) > 255:
            b = b[:252]
            while b and (b[-1] & 0xC0) == 0x80:
                b = b[:-1]
            if b and b[-1] >= 0xC0:
                b = b[:-1]
        off = len(pool)
        pool.append(len(b))
        pool.extend(b)
        len_prefixed_offsets[s] = off
        return off

    key_index_buf = bytearray()
    entry_table_buf = bytearray()
    entry_cursor = 0

    for h_key, entries in groups:
        key_off, key_byte_len = intern_key_utf8(h_key)
        mora_len = min(255, len(h_key))
        entry_count = min(65535, len(entries))
        key_index_buf.extend(struct.pack("<IIHBB", key_off, entry_cursor, entry_count, key_byte_len, mora_len))

        for surf, p_flags, weight, combined_gloss in entries[:entry_count]:
            surf_off = intern_len_prefixed(surf)
            gloss_off = intern_len_prefixed(combined_gloss) if combined_gloss else 0xFFFFFFFF
            entry_table_buf.extend(struct.pack("<IIIHH", surf_off, 0xFFFFFFFF, gloss_off, weight, p_flags))

        entry_cursor += entry_count

    header_size = 32
    key_index_offset = header_size
    entry_table_offset = key_index_offset + len(key_index_buf)
    string_pool_offset = entry_table_offset + len(entry_table_buf)
    total_file_bytes = string_pool_offset + len(pool)

    magic = 0x4A4B4D42  # "BMKJ"
    header = struct.pack(
        "<IHHIIIIII",
        magic,
        1,
        0,
        len(groups),
        entry_cursor,
        key_index_offset,
        entry_table_offset,
        string_pool_offset,
        total_file_bytes,
    )

    out_bin.parent.mkdir(parents=True, exist_ok=True)
    with out_bin.open("wb") as fp:
        fp.write(header)
        fp.write(key_index_buf)
        fp.write(entry_table_buf)
        fp.write(pool)

    run_sanity_checks(out_bin)
    print(
        f"  [DONE] Đã biên dịch {out_bin} ({total_file_bytes / (1024 * 1024):.2f} MB): "
        f"{len(groups):,} khóa Hiragana, {entry_cursor:,} mục từ, StringPool {len(pool) / (1024 * 1024):.2f} MB."
    )


def run_sanity_checks(bin_path: Path) -> None:
    data = bin_path.read_bytes()
    magic, ver, _, key_groups, entry_cnt, key_off, ent_off, pool_off, total_len = struct.unpack_from(
        "<IHHIIIIII", data, 0
    )
    assert magic == 0x4A4B4D42, "Sai magic BMKJ"
    assert ver == 1, "Sai version"
    assert total_len == len(data), "Sai kích thước file"
    assert entry_cnt >= 80000, f"Số mục từ quá ít ({entry_cnt})"

    def read_lp_str(off: int) -> str:
        if off == 0xFFFFFFFF:
            return ""
        ln = data[pool_off + off]
        return data[pool_off + off + 1 : pool_off + off + 1 + ln].decode("utf-8")

    def lookup_exact(target_hira: str) -> list[tuple[str, int, int, str]]:
        target_b = target_hira.encode("utf-8")
        lo, hi = 0, key_groups - 1
        while lo <= hi:
            mid = (lo + hi) // 2
            k_str_off, first_idx, cnt, k_len, _ = struct.unpack_from("<IIHBB", data, key_off + mid * 12)
            cur_b = data[pool_off + k_str_off : pool_off + k_str_off + k_len]
            if cur_b == target_b:
                res = []
                for i in range(cnt):
                    s_off, _, g_off, w, p_flags = struct.unpack_from("<IIIHH", data, ent_off + (first_idx + i) * 16)
                    res.append((read_lp_str(s_off), w, p_flags, read_lp_str(g_off)))
                return res
            elif cur_b < target_b:
                lo = mid + 1
            else:
                hi = mid - 1
        return []

    nhg = lookup_exact("にほんご")
    assert nhg and nhg[0][0] == "日本語", f"Sai にほんご: {nhg[:3]}"
    assert "nhật bản ngữ\x1f" in nhg[0][3] and "tiếng nhật" in nhg[0][3].lower(), f"Thiếu HV/nghĩa cho 日本語: {nhg[0]}"

    bk = lookup_exact("べんきょう")
    assert bk and bk[0][0] == "勉強", f"Sai べんきょう: {bk[:3]}"
    hv_bk, g_bk = bk[0][3].split("\x1f", 1)
    assert ("miễn cường" in hv_bk or "miễn cưỡng" in hv_bk) and "học" in g_bk and "miễn" not in g_bk, f"Bẫy nghĩa 勉強 chưa lọc sạch: {bk[0]}"

    tg = lookup_exact("てがみ")
    assert tg and tg[0][0] == "手紙" and "thư" in tg[0][3].lower() and "vệ sinh" not in tg[0][3].lower(), f"Sai 手紙: {tg[0]}"

    ari = lookup_exact("ありがとう")
    ari_surfaces = [x[0] for x in ari]
    assert ari_surfaces and ari_surfaces[0] == "ありがとう", f"ありがとう phải đứng trên 有難う: {ari[:3]}"

    kh = lookup_exact("こーひー")
    assert kh and kh[0][0] == "コーヒー" and (kh[0][2] & POS_FLAG_KATAKANA) != 0 and "cà phê" in kh[0][3].lower(), f"Sai コーヒー: {kh[:3]}"

    gk = lookup_exact("がっこう")
    assert gk and gk[0][0] == "学校" and "học hiệu" in gk[0][3].lower(), f"Shinjitai 学校 chưa ra HV học hiệu: {gk[0]}"

    hb = lookup_exact("ひとびと")
    assert any(x[0] == "人々" and "nhân nhân" in x[3].lower() for x in hb), f"Lặp 々 cho 人々 chưa đúng: {hb[:3]}"

    print("  [PASS] Tất cả 8 bài kiểm tra chất lượng nhị phân BMKJ (Sanity Checks) đều đạt!")


def main() -> int:
    repo_root = Path(__file__).resolve().parents[2]
    parser = argparse.ArgumentParser(description="Build BambooMintKey Japanese-Vietnamese Kana-Kanji dictionary.")
    parser.add_argument("--ja-cache-dir", type=Path, default=repo_root / ".cache" / "ja-sources")
    parser.add_argument("--zh-cache-dir", type=Path, default=repo_root / ".cache" / "zh-sources")
    parser.add_argument("--core-tsv", type=Path, default=repo_root / "dicts" / "ja" / "ja-vi-core.tsv")
    parser.add_argument("--out-tsv", type=Path, default=repo_root / "dicts" / "ja" / "ja-kana.tsv")
    parser.add_argument("--out-bin", type=Path, default=repo_root / "dicts" / "ja" / "ja-kana.bin")
    parser.add_argument("--out-license", type=Path, default=repo_root / "dicts" / "ja" / "LICENSE.txt")
    parser.add_argument("--profile", choices=("standard", "full"), default="standard")
    parser.add_argument("--compile-only", action="store_true")
    args = parser.parse_args()

    if not args.compile_only:
        build_tsv(args.ja_cache_dir, args.zh_cache_dir, args.core_tsv, args.out_tsv, args.out_license, args.profile)
    compile_binary(args.out_tsv, args.out_bin)
    return 0


if __name__ == "__main__":
    sys.exit(main())
