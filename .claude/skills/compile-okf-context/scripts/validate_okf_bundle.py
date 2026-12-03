#!/usr/bin/env python3
"""Validate the strict OKF v0.3 subset used by the Todo database bundle."""

from __future__ import annotations

import argparse
import re
from datetime import datetime
from pathlib import Path


OKF_VERSION = "0.3"
FRONTMATTER = re.compile(r"\A---\s*\n(.*?)\n---\s*\n(.*)\Z", re.DOTALL)
INDEX_ENTRY = re.compile(r"^\* \[([^]]+)]\(([^)]+\.md)\) - (.+)$")
MARKDOWN_LINK = re.compile(r"\[[^]]+]\(([^)]+\.md(?:#[^)]*)?)\)")
URI_SCHEME = re.compile(r"^[A-Za-z][A-Za-z0-9+.-]*:")
REQUIRED = ("type", "title", "description", "generated")
ROOT_KEYS = ("okf_version", "title", "description", "license")


def unquote(value: str) -> str:
    value = value.strip()
    if len(value) >= 2 and value[0] == value[-1] and value[0] in "'\"":
        return value[1:-1]
    return value


def parse_frontmatter(value: str) -> dict[str, object]:
    """Parse the keys used by this bundle without a third-party YAML dependency.

    Supports `key: value`, a list of `  - item` lines, and a mapping of `  key: value` lines.
    """
    result: dict[str, object] = {}
    active: str | None = None
    for line_number, line in enumerate(value.splitlines(), 1):
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        if line.startswith("  ") and active:
            container = result[active]
            item = line[2:]
            if item.startswith("- "):
                if container == {}:
                    container = result[active] = []
                if not isinstance(container, list):
                    raise ValueError(f"mixed list and mapping under {active} on line {line_number}")
                container.append(unquote(item[2:]))
                continue
            match = re.match(r"^([A-Za-z][A-Za-z0-9_-]*):\s+(.*)$", item)
            if not match:
                raise ValueError(f"unsupported frontmatter syntax on line {line_number}")
            if container == []:
                container = result[active] = {}
            if not isinstance(container, dict):
                raise ValueError(f"mixed list and mapping under {active} on line {line_number}")
            key, raw = match.groups()
            if key in container:
                raise ValueError(f"duplicate key {active}.{key}")
            container[key] = unquote(raw)
            continue
        match = re.match(r"^([A-Za-z][A-Za-z0-9_-]*):(?:\s+(.*))?$", line)
        if not match:
            raise ValueError(f"unsupported frontmatter syntax on line {line_number}")
        key, raw = match.groups()
        if key in result:
            raise ValueError(f"duplicate key {key}")
        if raw is None or raw == "":
            result[key] = {}
            active = key
        else:
            if raw[0] not in "'\"" and (": " in raw or " #" in raw):
                raise ValueError(f"quote the value of {key}; a plain YAML value cannot contain ': ' or ' #'")
            result[key] = unquote(raw)
            active = None
    return result


def validate_timestamp(value: object) -> bool:
    """Accept an RFC 3339 date-time with an offset, or a date only (OKF v0.3 section 5)."""
    if not isinstance(value, str):
        return False
    if re.fullmatch(r"\d{4}-\d{2}-\d{2}", value):
        return True
    if not re.fullmatch(r"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:\d{2})", value):
        return False
    try:
        datetime.fromisoformat(value.replace("Z", "+00:00"))
        return True
    except ValueError:
        return False


def resolve_link(source: Path, target: str, root: Path) -> Path:
    clean = target.split("#", 1)[0]
    if clean.startswith("/"):
        return root / clean.lstrip("/")
    return source.parent / clean


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bundle", type=Path)
    args = parser.parse_args()
    root = args.bundle.resolve()
    errors: list[str] = []
    files = sorted(root.rglob("*.md")) if root.is_dir() else []
    descriptions: dict[Path, str] = {}
    index_entries: list[tuple[Path, int, Path, str]] = []
    if not (root / "index.md").is_file():
        errors.append("missing root index.md")

    for path in files:
        relative = path.relative_to(root)
        text = path.read_text(encoding="utf-8").replace("\r\n", "\n")
        is_index = path.name == "index.md"
        match = FRONTMATTER.match(text)
        if is_index:
            body = text
            if path.parent == root:
                if not match:
                    errors.append(f"{relative}: root index needs frontmatter with okf_version")
                else:
                    body = match.group(2)
                    try:
                        metadata = parse_frontmatter(match.group(1))
                    except ValueError as error:
                        errors.append(f"{relative}: invalid YAML: {error}")
                        metadata = {}
                    for field in ROOT_KEYS:
                        if not metadata.get(field):
                            errors.append(f"{relative}: missing bundle field {field}")
                    if metadata.get("okf_version") and metadata["okf_version"] != OKF_VERSION:
                        errors.append(f"{relative}: okf_version is {metadata['okf_version']}, expected {OKF_VERSION}")
                    if re.search(r'^okf_version:[ \t]*[^"\'\s]', match.group(1), re.MULTILINE):
                        errors.append(f"{relative}: okf_version must be a quoted string")
            elif match:
                errors.append(f"{relative}: only the root index may have frontmatter")
            for line_number, line in enumerate(body.splitlines(), 1):
                if line.startswith("* "):
                    entry = INDEX_ENTRY.match(line)
                    if not entry:
                        errors.append(f"{relative}:{line_number}: invalid index entry")
                        continue
                    target = resolve_link(path, entry.group(2), root).resolve()
                    if not target.is_file():
                        errors.append(f"{relative}:{line_number}: missing target {entry.group(2)}")
                    else:
                        index_entries.append((relative, line_number, target, entry.group(3).strip()))
        else:
            if not match:
                errors.append(f"{relative}: missing YAML frontmatter")
                continue
            try:
                metadata = parse_frontmatter(match.group(1))
            except ValueError as error:
                errors.append(f"{relative}: invalid YAML: {error}")
                continue
            for field in REQUIRED:
                if field not in metadata or metadata[field] in (None, "", {}, []):
                    errors.append(f"{relative}: missing required field {field}")
            if "timestamp" in metadata:
                errors.append(f"{relative}: timestamp is the OKF v0.1 field; use generated.at")
            generated = metadata.get("generated")
            if generated not in (None, "", {}, []):
                if not isinstance(generated, dict):
                    errors.append(f"{relative}: generated must be a mapping with by and at")
                else:
                    if not generated.get("by"):
                        errors.append(f"{relative}: generated.by is missing")
                    if not validate_timestamp(generated.get("at")):
                        errors.append(f"{relative}: generated.at is not an RFC 3339 timestamp")
            resource = metadata.get("resource")
            if isinstance(resource, str) and resource and not URI_SCHEME.match(resource) and not resolve_link(path, resource, root).resolve().is_file():
                errors.append(f"{relative}: resource {resource} does not resolve; use a full URL for files outside the bundle")
            if isinstance(metadata.get("description"), str):
                descriptions[path.resolve()] = metadata["description"]
            if not match.group(2).strip():
                errors.append(f"{relative}: empty document body")

        for target in MARKDOWN_LINK.findall(text):
            if URI_SCHEME.match(target):
                continue
            resolved = resolve_link(path, target, root).resolve()
            if not resolved.is_relative_to(root):
                errors.append(f"{relative}: link {target} leaves the bundle; use a full URL")
            elif not resolved.is_file():
                errors.append(f"{relative}: missing internal link {target}")

    for relative, line_number, target, description in index_entries:
        if target in descriptions and descriptions[target] != description:
            errors.append(f"{relative}:{line_number}: description differs from {target.relative_to(root)}")

    if errors:
        for error in errors:
            print(f"ERROR: {error}")
        print(f"Validation failed with {len(errors)} error(s).")
        return 1
    print(f"Validated {len(files)} Markdown file(s) in {root} against OKF v{OKF_VERSION}.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
