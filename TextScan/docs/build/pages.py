# -*- coding: utf-8 -*-
"""Знаходить сторінки заголовків у PDF (після сторінки змісту) і зберігає їх у JSON."""
import json
import re
import subprocess
import sys

import content as C

pdf, out = sys.argv[1], sys.argv[2]
n = int(re.search(r"Pages:\s+(\d+)", subprocess.run(["pdfinfo", pdf], capture_output=True, text=True).stdout).group(1))
pages = []
for i in range(1, n + 1):
    t = subprocess.run(["pdftotext", "-f", str(i), "-l", str(i), "-layout", pdf, "-"], capture_output=True, text=True).stdout
    pages.append(re.sub(r"\s+", " ", t))

items = ([("h1", "ПЕРЕЛІК УМОВНИХ ПОЗНАЧЕНЬ, СКОРОЧЕНЬ І ТЕРМІНІВ")] + C.INTRO + C.CH1 + C.CH2 + C.CH3 + C.CH4
         + C.CONCL + [("h1", "ПЕРЕЛІК ДЖЕРЕЛ ПОСИЛАННЯ"), ("h1", "Додаток А. Лістинг програмного коду")])
toc_page = next(i for i, t in enumerate(pages) if "ЗМІСТ" in t)
result, cursor = {}, toc_page + 1
for kind, text in items:
    if kind not in ("h1", "h2"):
        continue
    probe = re.sub(r"\s+", " ", text)[:40]
    for i in range(cursor, n):
        if probe in pages[i]:
            result[text] = i + 1
            cursor = i
            break
    else:
        print("NOT FOUND:", text)
json.dump(result, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
for k, v in result.items():
    print(v, k)
