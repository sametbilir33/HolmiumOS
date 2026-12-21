
#!/usr/bin/env python3
from __future__ import annotations

import argparse
import re
import shutil
import sys
from pathlib import Path

EXCLUDED = {"Control", "ControlVisuals"}
ATTRIBUTE = "[global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]"

def split_args(value):
    result, current, depth = [], [], 0
    for char in value:
        if char in "<([{":
            depth += 1
        elif char in ">)]}":
            depth -= 1
        if char == "," and depth == 0:
            result.append("".join(current).strip())
            current = []
        else:
            current.append(char)
    if current:
        result.append("".join(current).strip())
    return result

def find_repo(start):
    for parent in [start, *start.parents]:
        gui = parent / "HolmiumOS" / "Drivers" / "ELF" / "Runtime" / "GuiCalls.cs"
        controls = parent / "HolmiumOS" / "GUI" / "Controls"
        if gui.is_file() and controls.is_dir():
            return parent, gui, controls
    raise FileNotFoundError("Proje kökü bulunamadı. Scripti repo içinde çalıştır.")

def parse_classes(controls_dir):
    classes = {}
    for path in sorted(controls_dir.glob("*.cs")):
        source = path.read_text(encoding="utf-8-sig")
        match = re.search(r"\bpublic\s+(?:(?:sealed|abstract|partial|static)\s+)*class\s+(\w+)\s*:\s*(?:[\w.]+\.)?Control\b", source)
        if not match:
            continue
        name = match.group(1)
        if name in EXCLUDED:
            continue
        classes[name] = (path, source)
    return classes

def default_expression(parameter):
    parameter = parameter.strip()
    if "=" in parameter:
        return parameter.split("=", 1)[1].strip()
    match = re.match(r"(?:(?:ref|out|in|params)\s+)?([\w?.]+)\s+(\w+)$", parameter)
    if not match:
        return None
    type_name, name = match.groups()
    key = name.lower()
    if key in {"x", "y", "width", "height"} and type_name == "int":
        return key
    if key in {"text", "title", "caption", "label"} and type_name == "string":
        return "value"
    if key in {"parentwindow", "window", "owner"}:
        return "app.Window"
    if key in {"groupname", "group"} and type_name == "string":
        return '"DefaultGroup"'
    return None

def find_constructor(name, source):
    pattern = rf"\bpublic\s+{re.escape(name)}\s*\((.*?)\)\s*(?::\s*base\s*\(.*?\))?\s*(?:\{{|;)"
    for match in re.finditer(pattern, source, re.S):
        raw = match.group(1).strip()
        params = split_args(raw) if raw else []
        expressions = []
        valid = True
        for parameter in params:
            expression = default_expression(parameter)
            if expression is None:
                valid = False
                break
            expressions.append(expression)
        if valid:
            return f"new {name}({', '.join(expressions)})"
    return None

def find_existing_ids(source):
    found = {}
    for name, number in re.findall(r"public\s+const\s+int\s+(Control\w+)\s*=\s*(\d+)\s*;", source):
        found[name] = int(number)
    return found

def find_existing_arms(source):
    return set(re.findall(r"\b(Control\w+)\s*=>\s*new\s+\w+\s*\(", source))

def discover_public_api(classes, gui_source):
    existing = set(re.findall(r"\b(?:public|private)\s+static\s+(?:unsafe\s+)?[\w<>,?.\[\]]+\s+(\w+)\s*\(", gui_source))
    report = {}
    for name, (_, source) in classes.items():
        members = []
        for match in re.finditer(r"\bpublic\s+(?:(?:static|virtual|override|sealed|readonly|event|new|abstract)\s+)*[\w<>,?.\[\]]+\s+(\w+)\s*(?=\(|\{|;)", source):
            member = match.group(1)
            if member not in existing and member not in {"Draw", "Click", "UpdateInput", "Invalidate", "Contains", "ClickAt"}:
                members.append(member)
        if members:
            report[name] = sorted(set(members))
    return report

def make_backup(path):
    target = path.with_name("bak.bak")
    index = 1
    while target.exists():
        target = path.with_name(f"bak_{index}.bak")
        index += 1
    shutil.copy2(path, target)
    return target

def main():
    parser = argparse.ArgumentParser(description="HolmiumOS GUI syscall yardımcı üreticisi")
    parser.add_argument("--apply", action="store_true", help="Uygun ControlCreate eşlemelerini GuiCalls.cs dosyasına ekle")
    parser.add_argument("--root", type=Path, help="Repo kök dizini")
    args = parser.parse_args()

    try:
        _, gui_path, controls_dir = find_repo((args.root or Path(__file__).resolve().parent).resolve())
        gui_source = gui_path.read_text(encoding="utf-8-sig")
        classes = parse_classes(controls_dir)
        ids = find_existing_ids(gui_source)
        arms = find_existing_arms(gui_source)
        next_id = max(ids.values(), default=0) + 1

        additions = []
        skipped = []
        for class_name, (_, source) in classes.items():
            constant = "Control" + class_name
            if constant in ids and constant in arms:
                continue
            constructor = find_constructor(class_name, source)
            if constructor is None:
                skipped.append((class_name, "Güvenli şekilde eşlenebilen constructor bulunamadı"))
                continue
            if constant not in ids:
                ids[constant] = next_id
                next_id += 1
                additions.append(("constant", f"    public const int {constant} = {ids[constant]};"))
            if constant not in arms:
                additions.append(("arm", f"                {constant} => {constructor},"))
            print(f"[EKLENECEK] {class_name}: {constructor}")

        print("\n--- Kontrol API taraması ---")
        report = discover_public_api(classes, gui_source)
        for name, members in sorted(report.items()):
            print(f"[ELLE İNCELE] {name}: {', '.join(members)}")
        for name, reason in skipped:
            print(f"[ATLANDI] {name}: {reason}")

        if not additions:
            print("\nOtomatik eklenebilecek yeni ControlCreate eşlemesi bulunamadı.")
            return

        if not args.apply:
            print(f"\nDry-run: {len(additions)} ekleme hazır. Uygulamak için --apply kullan.")
            return

        constant_lines = [line for kind, line in additions if kind == "constant"]
        arm_lines = [line for kind, line in additions if kind == "arm"]

        if constant_lines:
            marker = "    public static void Begin()"
            if marker not in gui_source:
                raise RuntimeError("Constant ekleme noktası bulunamadı.")
            gui_source = gui_source.replace(marker, "\n".join(constant_lines) + "\n\n" + marker, 1)

        if arm_lines:
            marker = "                _ => null"
            if marker not in gui_source:
                raise RuntimeError("ControlCreate switch ekleme noktası bulunamadı.")
            gui_source = gui_source.replace(marker, "\n".join(arm_lines) + "\n" + marker, 1)

        backup = make_backup(gui_path)
        gui_path.write_text(gui_source, encoding="utf-8")
        print(f"\n[OK] GuiCalls.cs güncellendi: {gui_path}")
        print(f"[YEDEK] {backup}")
        print("[BİLGİ] Başka hiçbir dosya değiştirilmedi.")

    except Exception as error:
        print(f"HATA: {error}", file=sys.stderr)
        sys.exit(1)

if __name__ == "__main__":
    main()
