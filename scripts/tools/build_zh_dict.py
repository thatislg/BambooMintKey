#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# BambooMintKey - Vietnamese Telex Input Method Editor for Windows, macOS & Linux
# Copyright (c) 2026 Dương Gia Long and LMO contributors
# SPDX-License-Identifier: MIT
"""
Công cụ tải nguồn dữ liệu mở (CVDICT, CC-CEDICT, Unicode Unihan, OpenCC),
chuẩn hóa Pinyin không thanh điệu, rút gọn nghĩa tiếng Việt, chấm trọng số tần suất,
xuất dicts/zh/zh-pinyin.tsv và biên dịch sang định dạng nhị phân memory-mapped
dicts/zh/zh-pinyin.bin (BMKZ v1).

Thiết kế theo: docs/2.Design/Phase14/014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md
"""

from __future__ import annotations

import argparse
import gzip
import io
import math
import os
import re
import struct
import sys
import urllib.request
import zipfile
from collections import defaultdict
from pathlib import Path

# =============================================================================
# URL nguồn dữ liệu mở chính thức
# =============================================================================

CVDICT_URLS = [
    "https://raw.githubusercontent.com/ph0ngp/CVDICT/main/CVDICT.u8",
    "https://raw.githubusercontent.com/ph0ngp/CVDICT/main/cvdict.u8",
    "https://raw.githubusercontent.com/ph0ngp/CVDICT/master/cvdict.u8",
]

CEDICT_URL = "https://www.mdbg.net/chinese/export/cedict/cedict_1_0_ts_utf-8_mdbg.txt.gz"
UNIHAN_URL = "https://www.unicode.org/Public/UCD/latest/ucd/Unihan.zip"
OPENCC_ST_CHARS_URL = "https://raw.githubusercontent.com/BYVoid/OpenCC/master/data/dictionary/STCharacters.txt"

# =============================================================================
# Bảng ~413 âm tiết Hán ngữ Bính âm chuẩn (đồng bộ 100% với PinyinSyllables.fs)
# 'ü' sau n, l viết là 'v' (nv, lv, nve, lve); sau j, q, x, y viết là 'u'.
# =============================================================================

VALID_SYLLABLES: set[str] = {
    "a", "ai", "an", "ang", "ao",
    "ba", "bai", "ban", "bang", "bao", "bei", "ben", "beng", "bi", "bian", "biao", "bie", "bin", "bing", "bo", "bu",
    "ca", "cai", "can", "cang", "cao", "ce", "cen", "ceng", "cha", "chai", "chan", "chang", "chao", "che", "chen",
    "cheng", "chi", "chong", "chou", "chu", "chua", "chuai", "chuan", "chuang", "chui", "chun", "chuo", "ci", "cong",
    "cou", "cu", "cuan", "cui", "cun", "cuo",
    "da", "dai", "dan", "dang", "dao", "de", "dei", "den", "deng", "di", "dia", "dian", "diao", "die", "ding", "diu",
    "dong", "dou", "du", "duan", "dui", "dun", "duo",
    "e", "ei", "en", "eng", "er",
    "fa", "fan", "fang", "fei", "fen", "feng", "fiao", "fo", "fou", "fu",
    "ga", "gai", "gan", "gang", "gao", "ge", "gei", "gen", "geng", "gong", "gou", "gu", "gua", "guai", "guan",
    "guang", "gui", "gun", "guo",
    "ha", "hai", "han", "hang", "hao", "he", "hei", "hen", "heng", "hong", "hou", "hu", "hua", "huai", "huan",
    "huang", "hui", "hun", "huo",
    "ji", "jia", "jian", "jiang", "jiao", "jie", "jin", "jing", "jiong", "jiu", "ju", "juan", "jue", "jun",
    "ka", "kai", "kan", "kang", "kao", "ke", "kei", "ken", "keng", "kong", "kou", "ku", "kua", "kuai", "kuan",
    "kuang", "kui", "kun", "kuo",
    "la", "lai", "lan", "lang", "lao", "le", "lei", "leng", "li", "lia", "lian", "liang", "liao", "lie", "lin",
    "ling", "liu", "lo", "long", "lou", "lu", "luan", "lun", "luo", "lv", "lve",
    "m", "ma", "mai", "man", "mang", "mao", "me", "mei", "men", "meng", "mi", "mian", "miao", "mie", "min", "ming",
    "miu", "mo", "mou", "mu",
    "n", "na", "nai", "nan", "nang", "nao", "ne", "nei", "nen", "neng", "ng", "ni", "nian", "niang", "niao", "nie",
    "nin", "ning", "niu", "nong", "nou", "nu", "nuan", "nuo", "nv", "nve",
    "o", "ou",
    "pa", "pai", "pan", "pang", "pao", "pei", "pen", "peng", "pi", "pian", "piao", "pie", "pin", "ping", "po", "pou",
    "pu",
    "qi", "qia", "qian", "qiang", "qiao", "qie", "qin", "qing", "qiong", "qiu", "qu", "quan", "que", "qun",
    "ran", "rang", "rao", "re", "ren", "reng", "ri", "rong", "rou", "ru", "rua", "ruan", "rui", "run", "ruo",
    "sa", "sai", "san", "sang", "sao", "se", "sen", "seng", "sha", "shai", "shan", "shang", "shao", "she", "shei",
    "shen", "sheng", "shi", "shou", "shu", "shua", "shuai", "shuan", "shuang", "shui", "shun", "shuo", "si", "song",
    "sou", "su", "suan", "sui", "sun", "suo",
    "ta", "tai", "tan", "tang", "tao", "te", "tei", "teng", "ti", "tian", "tiao", "tie", "ting", "tong", "tou", "tu",
    "tuan", "tui", "tun", "tuo",
    "wa", "wai", "wan", "wang", "wei", "wen", "weng", "wo", "wu",
    "xi", "xia", "xian", "xiang", "xiao", "xie", "xin", "xing", "xiong", "xiu", "xu", "xuan", "xue", "xun",
    "ya", "yan", "yang", "yao", "ye", "yi", "yin", "ying", "yo", "yong", "you", "yu", "yuan", "yue", "yun",
    "za", "zai", "zan", "zang", "zao", "ze", "zei", "zen", "zeng", "zha", "zhai", "zhan", "zhang", "zhao", "zhe",
    "zhei", "zhen", "zheng", "zhi", "zhong", "zhou", "zhu", "zhua", "zhuai", "zhuan", "zhuang", "zhui", "zhun",
    "zhuo", "zi", "zong", "zou", "zu", "zuan", "zui", "zun", "zuo",
}

# Bảng tra dấu thanh nguyên âm của Unihan kMandarin/kHanyuPinlu (ví dụ "xué" -> "xue", "lǜ" -> "lv")
TONE_CHAR_MAP = str.maketrans({
    "ā": "a", "á": "a", "ǎ": "a", "à": "a",
    "ē": "e", "é": "e", "ě": "e", "è": "e",
    "ī": "i", "í": "i", "ǐ": "i", "ì": "i",
    "ō": "o", "ó": "o", "ǒ": "o", "ò": "o",
    "ū": "u", "ú": "u", "ǔ": "u", "ù": "u",
    "ǖ": "v", "ǘ": "v", "ǚ": "v", "ǜ": "v", "ü": "v",
    "ń": "n", "ň": "n", "ǹ": "n",
    "ḿ": "m",
})

CEDICT_LINE_RE = re.compile(r"^(\S+)\s+(\S+)\s+\[([^\]]+)\]\s+/(.+)/\s*$")
BRACKET_PINYIN_RE = re.compile(r"\[[^\]]*\]")
LEADING_PAREN_RE = re.compile(r"^\([^)]{1,45}\)\s*")

# Trọng số ưu tiên đặc biệt cho các từ ghép CỰC KỲ phổ biến trong giao tiếp hằng ngày
# (bù cho việc CC-CEDICT không kèm tần suất từ ghép khẩu ngữ)
HIGH_FREQ_PHRASE_BOOST: dict[tuple[str, str], int] = {
    ("ni'hao", "你好"): 64200,
    ("xie'xie", "谢谢"): 64000,
    ("wo'men", "我们"): 63800,
    ("ni'men", "你们"): 63400,
    ("ta'men", "他们"): 63300,
    ("shen'me", "什么"): 63700,
    ("zen'me", "怎么"): 63200,
    ("zhe'ge", "这个"): 63100,
    ("na'ge", "那个"): 62900,
    ("ke'yi", "可以"): 63500,
    ("mei'you", "没有"): 63600,
    ("zhi'dao", "知道"): 63000,
    ("yi'jing", "已经"): 62800,
    ("xian'zai", "现在"): 63100,
    ("jin'tian", "今天"): 62900,
    ("ming'tian", "明天"): 62700,
    ("zuo'tian", "昨天"): 62500,
    ("shi'jian", "时间"): 62900,
    ("zhong'guo", "中国"): 63200,
    ("yue'nan", "越南"): 63000,
    ("tai'wan", "台湾"): 62600,
    ("ri'ben", "日本"): 62400,
    ("han'yu", "汉语"): 62500,
    ("zhong'wen", "中文"): 62800,
    ("xue'xi", "学习"): 62600,
    ("xue'xiao", "学校"): 61800,
    ("xue'sheng", "学生"): 61700,
    ("lao'shi", "老师"): 61900,
    ("peng'you", "朋友"): 62200,
    ("gong'zuo", "工作"): 62600,
    ("gong'si", "公司"): 62300,
    ("wen'ti", "问题"): 62500,
    ("fang'an", "方案"): 60500,
    ("fan'gan", "反感"): 56000,
    ("chang'an", "长安"): 58500,
    ("xi'an", "西安"): 59500,
    ("bei'jing", "北京"): 61800,
    ("shang'hai", "上海"): 61600,
    ("zai'jian", "再见"): 61500,
    ("dui'bu'qi", "对不起"): 61400,
    ("mei'guan'xi", "没关系"): 61200,
    ("gao'xing", "高兴"): 60800,
    ("xi'huan", "喜欢"): 62100,
    ("yi'wei", "以为"): 60200,
    ("yin'wei", "因为"): 62300,
    ("suo'yi", "所以"): 62200,
    ("dan'shi", "但是"): 62400,
    ("ru'guo", "如果"): 62100,
    ("sui'ran", "虽然"): 61000,
    ("er'qie", "而且"): 61200,
    ("zhe'yang", "这样"): 61800,
    ("na'yang", "那样"): 60500,
    ("yi'yang", "一样"): 61700,
    ("yi'qi", "一起"): 61900,
    ("yi'xia", "一下"): 61600,
    ("yi'dian", "一点"): 61500,
    ("nv'er", "女儿"): 60400,
    ("nv'sheng", "女生"): 59800,
    ("nan'sheng", "男生"): 59700,
}


def is_valid_cjk_word(word: str) -> bool:
    if not word or len(word) > 8:
        return False
    for ch in word:
        cp = ord(ch)
        is_cjk = (
            cp == 0x3007  # 〇
            or (0x3400 <= cp <= 0x4DBF)  # CJK Ext A
            or (0x4E00 <= cp <= 0x9FFF)  # CJK Unified Ideographs
            or (0x20000 <= cp <= 0x2A6DF)  # CJK Ext B
        )
        if not is_cjk:
            return False
    return True


def normalize_single_syllable(raw_syl: str) -> str | None:
    s = raw_syl.strip().lower()
    if not s:
        return None
    # Thay u: bằng v trước khi bỏ số thanh
    s = s.replace("u:", "v").translate(TONE_CHAR_MAP)
    # Bỏ chữ số thanh điệu 1..5 ở cuối
    s = re.sub(r"[1-5]+$", "", s)
    if s == "r":
        return "er"
    # Sau j, q, x, y thì 'ü' viết là 'u' theo chuẩn Hán ngữ Bính âm
    if len(s) >= 2 and s[0] in ("j", "q", "x", "y") and s[1] == "v":
        s = s[0] + "u" + s[2:]
    if s in VALID_SYLLABLES:
        return s
    return None


def normalize_cedict_pinyin(raw_pinyin: str, expected_char_len: int) -> str | None:
    tokens = raw_pinyin.strip().split()
    if not tokens:
        return None
    out: list[str] = []
    for tok in tokens:
        # Bỏ dấu phẩy nếu có nhưng nếu lệch cấu trúc thì loại
        tok_clean = tok.strip(",")
        if not tok_clean:
            continue
        norm = normalize_single_syllable(tok_clean)
        if norm is None:
            return None
        out.append(norm)
    if not out:
        return None
    # Đảm bảo số âm tiết khớp hợp lý với độ dài chữ Hán (cho phép chênh lệch tối đa 1 do erhua)
    if abs(len(out) - expected_char_len) > 1:
        return None
    return "'".join(out)


def clean_vi_gloss(raw_slash_defs: str, max_chars: int = 38) -> str:
    parts = [p.strip() for p in raw_slash_defs.split("/") if p.strip()]
    cleaned_senses: list[str] = []

    skip_prefixes = (
        "cl:", "lượng từ:", "xem ", "biến thể của", "biến thể cũ của",
        "dạng viết khác của", "như ", "cũng viết là", "tục gọi của",
        "cách viết cũ của", "từ cổ của", "variant of", "old variant of",
        "see ", "also written", "taiwan pr.", "pr.",
    )

    for p in parts:
        p_no_py = BRACKET_PINYIN_RE.sub("", p).strip()
        p_low = p_no_py.lower()
        if any(p_low.startswith(pref) for pref in skip_prefixes):
            continue
        # Bỏ phần chú thích ngoặc đơn ở đầu nếu sau nó vẫn còn nghĩa thực chất
        stripped_paren = LEADING_PAREN_RE.sub("", p_no_py).strip()
        candidate = stripped_paren if stripped_paren else p_no_py
        candidate = candidate.replace("~", "").strip()
        candidate = re.sub(r"\s+", " ", candidate).strip(" ;,.-")
        if not candidate:
            continue
        # Tách theo dấu chấm phẩy để lấy các nét nghĩa ngắn gọn nhất
        for sub in candidate.split(";"):
            sub_clean = sub.strip(" ,.")
            if sub_clean and sub_clean.lower() not in [x.lower() for x in cleaned_senses]:
                cleaned_senses.append(sub_clean)
            if len(cleaned_senses) >= 2:
                break
        if len(cleaned_senses) >= 2:
            break

    if not cleaned_senses:
        # Fallback nếu chỉ có 1 định nghĩa tham chiếu ngắn
        fallback = BRACKET_PINYIN_RE.sub("", parts[0]).strip() if parts else ""
        fallback = re.sub(r"\s+", " ", fallback).strip(" ;,")
        if not fallback:
            return ""
        cleaned_senses = [fallback]

    joined = "; ".join(cleaned_senses[:2])
    # Thay tab/newline nếu có để bảo toàn định dạng TSV
    joined = joined.replace("\t", " ").replace("\n", " ").replace("\r", " ")
    if len(joined) <= max_chars:
        return joined

    # Cắt mềm theo khoảng trắng tiếng Việt
    cut = joined[: max_chars - 1]
    last_space = cut.rfind(" ")
    if last_space >= 12:
        cut = cut[:last_space].rstrip(" ;,")
    return cut + "…"


def download_cached(urls: list[str] | str, cache_path: Path, label: str) -> Path:
    if cache_path.exists() and cache_path.stat().st_size > 1024:
        print(f"  [CACHE] Dùng lại {label}: {cache_path.name} ({cache_path.stat().st_size / 1024:.0f} KB)")
        return cache_path

    url_list = [urls] if isinstance(urls, str) else urls
    cache_path.parent.mkdir(parents=True, exist_ok=True)
    last_err: Exception | None = None

    for url in url_list:
        try:
            print(f"  [FETCH] Đang tải {label} từ {url} ...")
            req = urllib.request.Request(
                url,
                headers={"User-Agent": "BambooMintKey-DictBuilder/1.0 (+https://github.com/thatislg/BambooMintKey)"},
            )
            with urllib.request.urlopen(req, timeout=60) as resp:
                data = resp.read()
            if len(data) < 1024:
                raise RuntimeError(f"Dữ liệu tải về quá nhỏ ({len(data)} bytes)")
            cache_path.write_bytes(data)
            print(f"  [OK] Đã lưu {cache_path.name} ({len(data) / 1024:.0f} KB)")
            return cache_path
        except Exception as ex:
            last_err = ex
            print(f"  [WARN] Thử URL thất bại ({url}): {ex}")

    raise RuntimeError(f"Không thể tải {label}: {last_err}")


def parse_unihan(unihan_zip_path: Path):
    """
    Trích xuất từ Unihan.zip:
    - pinlu_freq[(char, syl)] -> int frequency từ kHanyuPinlu
    - mandarin_Syls[char] -> list[str] theo thứ tự ưu tiên từ kMandarin
    - kfreq[char] -> int (1..5) từ kFrequency
    - tghz_chars -> set[str] (8.105 chữ chuẩn từ kTGHZ2013)
    - hanviet[char] -> str (âm Hán Việt đầu tiên từ kVietnamese)
    - simp_of_trad / trad_of_simp từ kSimplifiedVariant / kTraditionalVariant
    """
    pinlu_freq: dict[tuple[str, str], int] = {}
    mandarin_syls: dict[str, list[str]] = defaultdict(list)
    kfreq: dict[str, int] = {}
    tghz_chars: set[str] = set()
    hanviet: dict[str, str] = {}

    pinlu_item_re = re.compile(r"([a-zA-Zāáǎàēéěèīíǐìōóǒòūúǔùǖǘǚǜüńňǹḿ1-5:]+)\((\d+)\)")

    with zipfile.ZipFile(unihan_zip_path, "r") as zf:
        for member in ("Unihan_Readings.txt", "Unihan_DictionaryLikeData.txt"):
            if member not in zf.namelist():
                continue
            with zf.open(member) as raw_fp:
                for raw_line in io.TextIOWrapper(raw_fp, encoding="utf-8"):
                    line = raw_line.strip()
                    if not line or line.startswith("#"):
                        continue
                    cols = line.split("\t", 2)
                    if len(cols) < 3:
                        continue
                    code_str, field, val = cols
                    if not code_str.startswith("U+"):
                        continue
                    ch = chr(int(code_str[2:], 16))
                    if not is_valid_cjk_word(ch):
                        continue

                    if field == "kHanyuPinlu":
                        for m in pinlu_item_re.finditer(val):
                            syl = normalize_single_syllable(m.group(1))
                            cnt = int(m.group(2))
                            if syl:
                                prev = pinlu_freq.get((ch, syl), 0)
                                if cnt > prev:
                                    pinlu_freq[(ch, syl)] = cnt
                    elif field == "kMandarin":
                        for tok in val.split():
                            syl = normalize_single_syllable(tok)
                            if syl and syl not in mandarin_syls[ch]:
                                mandarin_syls[ch].append(syl)
                    elif field == "kTGHZ2013":
                        tghz_chars.add(ch)
                        # kTGHZ2013 cũng chứa âm đọc chuẩn hiện đại: "123.450:xué"
                        for item in val.split():
                            if ":" in item:
                                _, py_part = item.split(":", 1)
                                for tok in py_part.split(","):
                                    syl = normalize_single_syllable(tok)
                                    if syl and syl not in mandarin_syls[ch]:
                                        mandarin_syls[ch].append(syl)
                    elif field == "kVietnamese":
                        first_hv = val.split()[0].strip().lower()
                        if first_hv and ch not in hanviet:
                            hanviet[ch] = first_hv
                    elif field == "kFrequency":
                        try:
                            kfreq[ch] = int(val.strip())
                        except ValueError:
                            pass

    return pinlu_freq, mandarin_syls, kfreq, tghz_chars, hanviet


def parse_opencc_st_chars(st_chars_path: Path) -> dict[str, list[str]]:
    """
    Đọc STCharacters.txt của OpenCC:
    Mỗi dòng: <Simp>\t<Trad1> <Trad2> ... (theo thứ tự ưu tiên chuẩn).
    """
    mapping: dict[str, list[str]] = {}
    for line in st_chars_path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split("\t")
        if len(parts) >= 2:
            simp = parts[0].strip()
            trads = [t.strip() for t in parts[1].split() if t.strip()]
            if simp and trads:
                mapping[simp] = trads
    return mapping


def parse_cedict_lines(lines_iter) -> dict[tuple[str, str, str], tuple[str, bool, bool]]:
    """
    Trả về dict[(pinyin_key, simp, trad)] -> (raw_slash_defs, is_archaic_or_variant, is_surname_only)
    """
    records: dict[tuple[str, str, str], list[str]] = defaultdict(list)
    for line in lines_iter:
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        m = CEDICT_LINE_RE.match(line)
        if not m:
            continue
        trad, simp, raw_py, raw_defs = m.group(1), m.group(2), m.group(3), m.group(4)
        if not is_valid_cjk_word(simp) or not is_valid_cjk_word(trad):
            continue
        if len(simp) != len(trad):
            continue
        # Trong CC-CEDICT, mục họ người viết hoa chữ đầu Pinyin (vd [Zhang1]); ưu tiên xếp dưới từ thường
        py_key = normalize_cedict_pinyin(raw_py, len(simp))
        if py_key is None:
            continue
        records[(py_key, simp, trad)].append(raw_defs)

    merged: dict[tuple[str, str, str], tuple[str, bool, bool]] = {}
    archaic_markers = (
        "old variant of", "archaic variant of", "archaic", "biến thể cũ của", "cách viết cũ của", "từ cổ của"
    )
    surname_markers = ("surname ", "họ ")

    for key, defs_list in records.items():
        # Đẩy các định nghĩa thường lên trước định nghĩa họ tên / biến thể
        normal_defs = []
        other_defs = []
        for d in defs_list:
            d_low = d.lower()
            if any(d_low.startswith(sm) for sm in surname_markers) or any(am in d_low for am in archaic_markers):
                other_defs.append(d)
            else:
                normal_defs.append(d)
        ordered = normal_defs + other_defs
        combined = "/".join(ordered)
        comb_low = combined.lower()
        is_archaic = (len(normal_defs) == 0) and any(am in comb_low for am in archaic_markers)
        is_surname_only = (len(normal_defs) == 0) and any(comb_low.startswith(sm) for sm in surname_markers)
        merged[key] = (combined, is_archaic, is_surname_only)

    return merged


def compute_char_score(
    simp_char: str,
    trad_char: str,
    syl: str,
    pinlu_freq: dict[tuple[str, str], int],
    mandarin_syls: dict[str, list[str]],
    kfreq: dict[str, int],
    tghz_chars: set[str],
    opencc_map: dict[str, list[str]],
) -> int:
    # Tra tần suất thực kHanyuPinlu trên cả mặt chữ Giản thể và Phồn thể
    # Hệ số 2150.0 trải đều log(1 + freq) cho freq tới ~100.000 mà không chạm trần sớm (的 > 地 > 得)
    freq = max(pinlu_freq.get((simp_char, syl), 0), pinlu_freq.get((trad_char, syl), 0))
    if freq > 0:
        base = 38000 + min(27000, int(2150.0 * math.log(1.0 + freq)))
    else:
        kf = min(kfreq.get(simp_char, 6), kfreq.get(trad_char, 6))
        if kf <= 5:
            base = 20000 + (6 - kf) * 3500
        elif simp_char in tghz_chars or trad_char in tghz_chars:
            base = 16500
        else:
            base = 6000

        # Hệ số âm đọc chính vs phụ cho chữ đa âm không nằm trong kHanyuPinlu
        syl_list = mandarin_syls.get(simp_char) or mandarin_syls.get(trad_char) or []
        if syl_list and syl != syl_list[0]:
            base = int(base * 0.68)

    # Hệ số thứ tự biến thể Phồn thể 1-nhiều theo OpenCC (vd 发 -> 發 đứng trước 髮)
    trads = opencc_map.get(simp_char)
    if trads and len(trads) > 1:
        if trad_char in trads:
            idx = trads.index(trad_char)
            if idx == 1:
                base = int(base * 0.86)
            elif idx >= 2:
                base = int(base * 0.74)
        else:
            # Biến thể Phồn thể lạ không nằm trong OpenCC STCharacters -> hạ mạnh để tránh nhiễu
            base = int(base * 0.55)

    return max(1, min(65500, base))


def build_tsv(cache_dir: Path, out_tsv: Path, out_license: Path) -> None:
    print("=== [1/2] Tải và tổng hợp dữ liệu từ điển Trung - Việt ===")
    cvdict_path = download_cached(CVDICT_URLS, cache_dir / "cvdict.u8", "CVDICT (Trung-Việt, CC BY-SA 4.0)")
    cedict_gz_path = download_cached(CEDICT_URL, cache_dir / "cedict_ts.u8.gz", "CC-CEDICT (MDBG, CC BY-SA 4.0)")
    unihan_zip_path = download_cached(UNIHAN_URL, cache_dir / "Unihan.zip", "Unicode Unihan (Unicode License v3)")
    opencc_path = download_cached(OPENCC_ST_CHARS_URL, cache_dir / "STCharacters.txt", "OpenCC STCharacters (Apache-2.0)")

    print("  [PARSE] Đang đọc Unihan & OpenCC ...")
    pinlu_freq, mandarin_syls, kfreq, tghz_chars, hanviet = parse_unihan(unihan_zip_path)
    opencc_map = parse_opencc_st_chars(opencc_path)

    print("  [PARSE] Đang đọc CVDICT & CC-CEDICT ...")
    cv_entries = parse_cedict_lines(cvdict_path.read_text(encoding="utf-8", errors="replace").splitlines())
    with gzip.open(cedict_gz_path, "rt", encoding="utf-8", errors="replace") as gz_fp:
        en_entries = parse_cedict_lines(gz_fp)

    # Hợp nhất tập khóa (pinyin_key, simp, trad) từ cả CVDICT và CC-CEDICT
    all_keys = set(cv_entries.keys()) | set(en_entries.keys())

    # Bổ sung chữ đơn chuẩn từ Unihan (8.105 chữ thông dụng) nếu còn thiếu
    for ch in tghz_chars:
        syls = mandarin_syls.get(ch, [])
        if not syls:
            continue
        trads = opencc_map.get(ch, [ch])
        for syl in syls[:2]:
            for tr in trads[:2]:
                if is_valid_cjk_word(tr):
                    all_keys.add((syl, ch, tr))

    # Tính trước điểm chữ đơn tốt nhất cho mỗi chữ Giản thể để ước lượng điểm từ ghép
    best_single_char_score: dict[str, int] = {}
    for py_key, simp, trad in all_keys:
        if len(simp) == 1 and "'" not in py_key:
            sc = compute_char_score(simp, trad, py_key, pinlu_freq, mandarin_syls, kfreq, tghz_chars, opencc_map)
            if sc > best_single_char_score.get(simp, 0):
                best_single_char_score[simp] = sc

    rows: list[tuple[str, str, str, int, str]] = []
    skipped_archaic = 0

    for py_key, simp, trad in all_keys:
        cv_info = cv_entries.get((py_key, simp, trad))
        en_info = en_entries.get((py_key, simp, trad))

        is_archaic = (en_info and en_info[1]) or (cv_info and cv_info[1])
        # Loại bỏ các biến thể chữ cổ hiếm gặp làm loãng danh sách Phồn thể
        if is_archaic and simp not in tghz_chars:
            skipped_archaic += 1
            continue
        if len(simp) == 1 and simp != trad:
            allowed_trads = opencc_map.get(simp)
            if allowed_trads and trad not in allowed_trads and is_archaic:
                skipped_archaic += 1
                continue

        is_surname_only = bool((en_info and en_info[2]) or (cv_info and cv_info[2]))

        # Lấy nghĩa tiếng Việt ưu tiên từ CVDICT; nếu chỉ có chữ đơn mới từ Unihan thì lấy âm Hán Việt
        gloss_vi = ""
        if cv_info:
            gloss_vi = clean_vi_gloss(cv_info[0])
        if not gloss_vi and len(simp) == 1:
            hv = hanviet.get(simp) or hanviet.get(trad)
            if hv:
                gloss_vi = f"[{hv}]"

        # Chấm điểm trọng số (1..65535)
        if (py_key, simp) in HIGH_FREQ_PHRASE_BOOST:
            weight = HIGH_FREQ_PHRASE_BOOST[(py_key, simp)]
            if len(simp) == 1 and simp in opencc_map and trad in opencc_map[simp]:
                idx = opencc_map[simp].index(trad)
                if idx > 0:
                    weight = int(weight * (0.85 ** idx))
        elif len(simp) == 1:
            weight = compute_char_score(simp, trad, py_key, pinlu_freq, mandarin_syls, kfreq, tghz_chars, opencc_map)
            if is_surname_only and weight < 35000:
                weight = int(weight * 0.75)
        else:
            # Từ ghép 2..8 chữ: trung bình hình học điểm chữ thành phần + thưởng từ song âm tiết hiện đại
            char_scores = [max(6000, best_single_char_score.get(c, 12000)) for c in simp]
            log_mean = sum(math.log(s) for s in char_scores) / len(char_scores)
            geo_mean = math.exp(log_mean)
            length_bonus = 4500 if len(simp) == 2 else (2500 if len(simp) in (3, 4) else 500)
            common_bonus = 0 if is_surname_only else 3200
            vi_bonus = 1200 if gloss_vi else 0
            weight = int(0.72 * geo_mean) + length_bonus + common_bonus + vi_bonus

            # Ưu tiên biến thể Phồn thể khớp với OpenCC trên từng ký tự
            mismatch_penalty = 0
            for sc_ch, tc_ch in zip(simp, trad):
                allowed = opencc_map.get(sc_ch)
                if allowed and len(allowed) > 1 and tc_ch in allowed:
                    mismatch_penalty += allowed.index(tc_ch) * 1800
            weight -= mismatch_penalty

        weight = max(1, min(65535, weight))
        trad_col = "" if trad == simp else trad
        rows.append((py_key, simp, trad_col, weight, gloss_vi))

    # Sắp xếp chuẩn: pinyin_key tăng dần (ASCII Ordinal), weight giảm dần, simp tăng dần
    rows.sort(key=lambda r: (r[0], -r[3], r[1], r[2]))

    out_tsv.parent.mkdir(parents=True, exist_ok=True)
    with out_tsv.open("w", encoding="utf-8", newline="\n") as fp:
        fp.write("# BambooMintKey Chinese-Vietnamese Pinyin Dictionary v1\n")
        fp.write("# License: Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)\n")
        fp.write("# Sources: CVDICT (Phong Phan), CC-CEDICT (MDBG), Unicode Unihan, OpenCC (BYVoid)\n")
        fp.write("# Columns: pinyin_key<TAB>simplified<TAB>traditional_if_diff<TAB>weight<TAB>gloss_vi\n")
        for py_key, simp, trad_col, weight, gloss_vi in rows:
            fp.write(f"{py_key}\t{simp}\t{trad_col}\t{weight}\t{gloss_vi}\n")

    license_text = """BambooMintKey Chinese–Vietnamese Pinyin Dictionary Data (`dicts/zh/`)
=======================================================================

License: Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)
License URL: https://creativecommons.org/licenses/by-sa/4.0/

IMPORTANT NOTE ON SEPARATION OF WORKS:
This directory (`dicts/zh/`) contains standalone lexical data files distributed
independently alongside the BambooMintKey software. While BambooMintKey's source
code and executable binaries are licensed under the MIT License, the dictionary
data files in this folder (`zh-pinyin.tsv`, `zh-pinyin.bin`) are derivative
database works licensed under CC BY-SA 4.0.

Attribution of Upstream Open Data Sources:
------------------------------------------
1. CVDICT (Chinese–Vietnamese Dictionary)
   - Author: Phong Phan (https://github.com/ph0ngp/CVDICT)
   - License: CC BY-SA 4.0

2. CC-CEDICT (Community-maintained Chinese–English Dictionary)
   - Maintainer: MDBG (https://www.mdbg.net/chinese/dictionary?page=cc-cedict)
   - Original baseline: Paul Denisowski (CEDICT, 1997)
   - License: CC BY-SA 4.0

3. Unicode Unihan Database (kMandarin, kHanyuPinlu, kTGHZ2013, kFrequency, kVietnamese)
   - Copyright (c) 1991-2026 Unicode, Inc. (https://www.unicode.org/charts/unihan.html)
   - License: Unicode License v3 (https://www.unicode.org/license.txt)

4. OpenCC (Open Chinese Convert — STCharacters)
   - Author: Carbo Kuo / BYVoid and contributors (https://github.com/BYVoid/OpenCC)
   - License: Apache License 2.0
"""
    out_license.write_text(license_text, encoding="utf-8", newline="\n")

    size_mb = out_tsv.stat().st_size / (1024 * 1024)
    print(f"  [DONE] Đã ghi {len(rows):,} mục vào {out_tsv} ({size_mb:.2f} MB), bỏ {skipped_archaic:,} dị thể cổ.")


def compile_binary(in_tsv: Path, out_bin: Path) -> None:
    print(f"=== [2/2] Biên dịch nhị phân BMKZ v1: {in_tsv} -> {out_bin} ===")
    groups: list[tuple[str, list[tuple[str, str, int, str]]]] = []
    cur_key: str | None = None
    cur_list: list[tuple[str, str, int, str]] = []
    total_entries = 0

    with in_tsv.open("r", encoding="utf-8") as fp:
        for raw_line in fp:
            line = raw_line.rstrip("\r\n")
            if not line or line.startswith("#"):
                continue
            cols = line.split("\t")
            if len(cols) < 4:
                continue
            py_key = cols[0]
            simp = cols[1]
            trad_col = cols[2]
            weight = int(cols[3])
            gloss_vi = cols[4] if len(cols) >= 5 else ""

            # Xác thực mọi âm tiết đều thuộc VALID_SYLLABLES
            for syl in py_key.split("'"):
                if syl not in VALID_SYLLABLES:
                    raise ValueError(f"Âm tiết không hợp lệ '{syl}' trong khóa '{py_key}'")

            if py_key != cur_key:
                if cur_key is not None:
                    groups.append((cur_key, cur_list))
                cur_key = py_key
                cur_list = []
            cur_list.append((simp, trad_col, weight, gloss_vi))
            total_entries += 1

    if cur_key is not None:
        groups.append((cur_key, cur_list))

    # Kiểm tra thứ tự khóa tăng dần tuyệt đối theo byte ASCII
    for i in range(1, len(groups)):
        if groups[i - 1][0].encode("ascii") >= groups[i][0].encode("ascii"):
            raise ValueError(f"Thứ tự khóa chưa sắp chuẩn tại: {groups[i - 1][0]} vs {groups[i][0]}")

    # Xây dựng StringPool đã khử trùng lặp:
    # - Với khóa ASCII của KeyIndex: lưu raw bytes và trỏ thẳng vào byte đầu tiên
    # - Với chuỗi mục từ (Simp, Trad, GlossVi): lưu [len: uint8][utf8_bytes...] (tối đa 255 bytes)
    pool = bytearray()
    raw_key_offsets: dict[str, tuple[int, int]] = {}
    len_prefixed_offsets: dict[str, int] = {}

    def intern_key_ascii(s: str) -> tuple[int, int]:
        existing = raw_key_offsets.get(s)
        if existing is not None:
            return existing
        b = s.encode("ascii")
        if len(b) > 255:
            raise ValueError(f"Khóa Pinyin quá dài (>255B): {s}")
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
            # Cắt an toàn ranh giới UTF-8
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

    for py_key, entries in groups:
        key_off, key_len = intern_key_ascii(py_key)
        syl_count = min(255, py_key.count("'") + 1)
        entry_count = min(65535, len(entries))

        # KeyIndexRecord (12 bytes): <IIHBB
        key_index_buf.extend(struct.pack("<IIHBB", key_off, entry_cursor, entry_count, key_len, syl_count))

        for simp, trad_col, weight, gloss_vi in entries[:entry_count]:
            simp_off = intern_len_prefixed(simp)
            trad_off = intern_len_prefixed(trad_col) if trad_col else 0xFFFFFFFF
            gloss_off = intern_len_prefixed(gloss_vi) if gloss_vi else 0xFFFFFFFF
            # DictEntryRecord (16 bytes): <IIIHH
            entry_table_buf.extend(struct.pack("<IIIHH", simp_off, trad_off, gloss_off, weight, 0))

        entry_cursor += entry_count

    header_size = 32
    key_index_offset = header_size
    entry_table_offset = key_index_offset + len(key_index_buf)
    string_pool_offset = entry_table_offset + len(entry_table_buf)
    total_file_bytes = string_pool_offset + len(pool)

    # Header (32 bytes): <IHHIIIIII -> 4 + 2 + 2 + 6*4 = 32 bytes
    magic = 0x5A4B4D42  # "BMKZ"
    header = struct.pack(
        "<IHHIIIIII",
        magic,
        1,  # Version = 1
        0,  # Flags = 0
        len(groups),
        entry_cursor,
        key_index_offset,
        entry_table_offset,
        string_pool_offset,
        total_file_bytes,
    )
    assert len(header) == 32

    out_bin.parent.mkdir(parents=True, exist_ok=True)
    with out_bin.open("wb") as fp:
        fp.write(header)
        fp.write(key_index_buf)
        fp.write(entry_table_buf)
        fp.write(pool)

    run_sanity_checks(out_bin)
    print(
        f"  [DONE] Đã biên dịch {out_bin} ({total_file_bytes / (1024 * 1024):.2f} MB): "
        f"{len(groups):,} khóa, {entry_cursor:,} mục từ, StringPool {len(pool) / (1024 * 1024):.2f} MB."
    )


def run_sanity_checks(bin_path: Path) -> None:
    data = bin_path.read_bytes()
    magic, ver, _, key_groups, entry_cnt, key_off, ent_off, pool_off, total_len = struct.unpack_from(
        "<IHHIIIIII", data, 0
    )
    assert magic == 0x5A4B4D42, "Sai magic BMKZ"
    assert ver == 1, "Sai version"
    assert total_len == len(data), "Sai kích thước file"
    assert entry_cnt >= 80000, f"Số mục từ quá ít ({entry_cnt}), kiểm tra lại nguồn tải!"

    def read_lp_str(off: int) -> str:
        if off == 0xFFFFFFFF:
            return ""
        ln = data[pool_off + off]
        return data[pool_off + off + 1 : pool_off + off + 1 + ln].decode("utf-8")

    def lookup_exact(target_key: str) -> list[tuple[str, str, int, str]]:
        target_b = target_key.encode("ascii")
        lo, hi = 0, key_groups - 1
        while lo <= hi:
            mid = (lo + hi) // 2
            k_str_off, first_idx, cnt, k_len, _ = struct.unpack_from("<IIHBB", data, key_off + mid * 12)
            cur_b = data[pool_off + k_str_off : pool_off + k_str_off + k_len]
            if cur_b == target_b:
                res = []
                for i in range(cnt):
                    s_off, t_off, g_off, w, _ = struct.unpack_from("<IIIHH", data, ent_off + (first_idx + i) * 16)
                    res.append((read_lp_str(s_off), read_lp_str(t_off), w, read_lp_str(g_off)))
                return res
            elif cur_b < target_b:
                lo = mid + 1
            else:
                hi = mid - 1
        return []

    de_res = lookup_exact("de")
    assert de_res and de_res[0][0] == "的", f"Khóa 'de' không ra '的' ở đầu: {de_res[:3]}"

    shi_res = lookup_exact("shi")
    assert any(r[0] == "是" for r in shi_res[:3]), f"Khóa 'shi' không có '是' trong Top 3: {shi_res[:5]}"

    xx_res = lookup_exact("xue'xi")
    assert xx_res and xx_res[0][0] == "学习" and xx_res[0][1] == "學習", f"Sai 'xue\\'xi': {xx_res[:3]}"
    assert "học" in xx_res[0][3].lower(), f"Thiếu nghĩa tiếng Việt cho '学习': {xx_res[0]}"

    fa_res = lookup_exact("fa")
    fa_trads = [r[1] for r in fa_res if r[0] == "发"]
    assert "發" in fa_trads and "髮" in fa_trads, f"Thiếu cặp biến thể 發/髮 cho 'fa': {fa_res[:6]}"
    assert fa_trads.index("發") < fa_trads.index("髮"), "Thứ tự 發 phải đứng trước 髮"

    nver_res = lookup_exact("nv'er")
    assert any(r[0] == "女儿" and r[1] == "女兒" for r in nver_res), f"Thiếu '女儿' cho nv'er: {nver_res[:3]}"

    print("  [PASS] Tất cả 7 bài kiểm tra chất lượng nhị phân BMKZ (Sanity Checks) đều đạt!")


def main() -> int:
    repo_root = Path(__file__).resolve().parents[2]
    parser = argparse.ArgumentParser(description="Build BambooMintKey Chinese-Vietnamese Pinyin dictionary.")
    parser.add_argument("--cache-dir", type=Path, default=repo_root / ".cache" / "zh-sources")
    parser.add_argument("--out-tsv", type=Path, default=repo_root / "dicts" / "zh" / "zh-pinyin.tsv")
    parser.add_argument("--out-bin", type=Path, default=repo_root / "dicts" / "zh" / "zh-pinyin.bin")
    parser.add_argument("--out-license", type=Path, default=repo_root / "dicts" / "zh" / "LICENSE.txt")
    parser.add_argument("--compile-only", action="store_true", help="Chỉ biên dịch từ file TSV đã có sẵn.")
    args = parser.parse_args()

    if not args.compile_only:
        build_tsv(args.cache_dir, args.out_tsv, args.out_license)
    compile_binary(args.out_tsv, args.out_bin)
    return 0


if __name__ == "__main__":
    sys.exit(main())
