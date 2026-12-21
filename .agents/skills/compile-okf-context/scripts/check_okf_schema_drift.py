#!/usr/bin/env python3
"""Verify that docs/okf/todo-database structural sections match a live migrated SQLite database."""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

sys.dont_write_bytecode = True

from extract_sqlite_schema import extract
from generate_todo_bundle import slug


def extract_section(markdown: str, heading: str) -> list[str]:
    pattern = rf"^## {re.escape(heading)}\r?\n(.*?)(?=^## |\Z)"
    match = re.search(pattern, markdown, flags=re.MULTILINE | re.DOTALL)
    if not match:
        return []
    return [line.strip() for line in match.group(1).strip().splitlines() if line.strip()]


def expected_schema_rows(table: dict[str, object]) -> list[str]:
    rows = [
        "| Column | SQLite type | Null | Default | Role |",
        "| --- | --- | --- | --- | --- |",
    ]
    foreign_columns = {str(item["from"]): str(item["table"]) for item in table["foreign_keys"]}
    for column in table["columns"]:
        column_name = str(column["name"])
        roles = []
        if int(column["pk"]):
            roles.append(f"primary key position {column['pk']}")
        if column_name in foreign_columns:
            roles.append(f"foreign key to {foreign_columns[column_name]}.Id")
        role = "; ".join(roles) if roles else "value"
        default = str(column["dflt_value"]) if column["dflt_value"] is not None else "-"
        nullable = "No" if int(column["notnull"]) or int(column["pk"]) else "Yes"
        rows.append(f"| `{column_name}` | `{column['type'] or 'ANY'}` | {nullable} | `{default}` | {role} |")
    return rows


def expected_relationship_lines(table: dict[str, object], table_names: set[str]) -> list[str]:
    if not table["foreign_keys"]:
        return ["No foreign keys originate from this table."]
    lines = []
    for relationship in sorted(table["foreign_keys"], key=lambda item: str(item["from"])):
        target = str(relationship["table"])
        target_text = f"[{target}]({slug(target)}.md)" if target in table_names else target
        lines.append(
            f"- `{relationship['from']}` references {target_text}.`{relationship['to']}`; "
            f"delete `{relationship['on_delete']}`, update `{relationship['on_update']}`."
        )
    return lines


def expected_index_lines(table: dict[str, object]) -> list[str]:
    if not table["indexes"]:
        return ["No secondary indexes are defined."]
    lines = []
    for item in sorted(table["indexes"], key=lambda value: str(value["name"])):
        columns = ", ".join(f"`{column['name']}`" for column in item["columns"])
        properties = ["unique" if int(item["unique"]) else "non-unique"]
        if int(item["partial"]):
            properties.append("partial")
        lines.append(f"- `{item['name']}` on {columns}: {', '.join(properties)}.")
    return lines


def expected_check_lines(table: dict[str, object]) -> list[str]:
    create_sql = str(table["sql"] or "")
    checks = re.findall(r'CONSTRAINT\s+"([^"]+)"\s+CHECK\s+\((.*?)\)(?:,|\r?\n)', create_sql, re.DOTALL)
    lines = []
    for check_name, expression in checks:
        normalized = " ".join(expression.split())
        lines.append(f"- Check `{check_name}` enforces `{normalized}`.")
    return lines


def check_drift(schema: dict[str, object], bundle: Path) -> list[str]:
    errors: list[str] = []
    tables = sorted(
        (
            table
            for table in schema["tables"]
            if not str(table["name"]).startswith("__EFMigrations")
            and not str(table["name"]).startswith("sqlite_")
        ),
        key=lambda item: str(item["name"]),
    )
    table_names = {str(table["name"]) for table in tables}
    expected_files = {f"{slug(str(table['name']))}.md": table for table in tables}

    tables_dir = bundle / "tables"
    if not tables_dir.is_dir():
        return [f"Missing tables directory: {tables_dir}"]

    actual_files = {
        path.name
        for path in tables_dir.glob("*.md")
        if path.name != "index.md"
    }
    for missing in sorted(expected_files.keys() - actual_files):
        errors.append(f"Missing table document tables/{missing}")
    for extra in sorted(actual_files - expected_files.keys()):
        errors.append(f"Unexpected extra table document tables/{extra}")

    tables_index_path = tables_dir / "index.md"
    if tables_index_path.is_file():
        index_text = tables_index_path.read_text(encoding="utf-8")
        indexed_targets = re.findall(r"^\* \[([^\]]+)\]\(([^)]+)\)", index_text, flags=re.MULTILINE)
        expected_targets = [(str(table["name"]), f"{slug(str(table['name']))}.md") for table in tables]
        if indexed_targets != expected_targets:
            errors.append(
                f"tables/index.md entries {indexed_targets} do not match live tables {expected_targets}"
            )
    else:
        errors.append("Missing tables/index.md")

    db_doc_path = bundle / "databases" / "okf-todo.md"
    if db_doc_path.is_file():
        db_doc_text = db_doc_path.read_text(encoding="utf-8")
        expected_count_phrase = f"currently contains {len(tables)} physical application tables."
        if expected_count_phrase not in db_doc_text:
            errors.append(
                f"databases/okf-todo.md does not state '{expected_count_phrase}'"
            )
    else:
        errors.append("Missing databases/okf-todo.md")

    expected_global_relationships: list[str] = []
    for file_name, table in sorted(expected_files.items()):
        table_name = str(table["name"])
        for relation in table["foreign_keys"]:
            expected_global_relationships.append(
                f"- [{table_name}](../tables/{slug(table_name)}.md).`{relation['from']}` -> "
                f"[{relation['table']}](../tables/{slug(str(relation['table']))}.md).`{relation['to']}`; "
                f"delete `{relation['on_delete']}`."
            )

        doc_path = tables_dir / file_name
        if not doc_path.is_file():
            continue

        markdown = doc_path.read_text(encoding="utf-8")

        actual_schema = extract_section(markdown, "Schema")
        want_schema = expected_schema_rows(table)
        if actual_schema != want_schema:
            errors.append(
                f"tables/{file_name}: ## Schema drift.\n  Expected: {want_schema}\n  Actual:   {actual_schema}"
            )

        actual_rels = extract_section(markdown, "Relationships")
        want_rels = expected_relationship_lines(table, table_names)
        if actual_rels != want_rels:
            errors.append(
                f"tables/{file_name}: ## Relationships drift.\n  Expected: {want_rels}\n  Actual:   {actual_rels}"
            )

        actual_indexes = extract_section(markdown, "Indexes")
        want_indexes = expected_index_lines(table)
        if actual_indexes != want_indexes:
            errors.append(
                f"tables/{file_name}: ## Indexes drift.\n  Expected: {want_indexes}\n  Actual:   {actual_indexes}"
            )

        integrity_lines = [
            line
            for line in extract_section(markdown, "Integrity Rules")
            if line.startswith("- Check `")
        ]
        want_checks = expected_check_lines(table)
        if integrity_lines != want_checks:
            errors.append(
                f"tables/{file_name}: CHECK constraints drift.\n  Expected: {want_checks}\n  Actual:   {integrity_lines}"
            )

    rel_ref_path = bundle / "references" / "relationships.md"
    if rel_ref_path.is_file():
        rel_lines = [
            line.strip()
            for line in rel_ref_path.read_text(encoding="utf-8").splitlines()
            if line.strip().startswith("- [")
        ]
        if rel_lines != sorted(expected_global_relationships):
            errors.append(
                "references/relationships.md foreign-key graph does not match live SQLite schema."
            )
    else:
        errors.append("Missing references/relationships.md")

    return errors


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    source_group = parser.add_mutually_exclusive_group(required=True)
    source_group.add_argument("--database", type=Path, help="Path to a migrated SQLite database file.")
    source_group.add_argument("--schema", type=Path, help="Path to extracted SQLite schema JSON.")
    parser.add_argument(
        "--bundle",
        type=Path,
        default=Path("docs/okf/todo-database"),
        help="Path to the OKF bundle directory.",
    )
    args = parser.parse_args()

    if args.database is not None:
        if not args.database.is_file():
            parser.error(f"database does not exist: {args.database}")
        schema = extract(args.database)
    else:
        if not args.schema.is_file():
            parser.error(f"schema JSON does not exist: {args.schema}")
        schema = json.loads(args.schema.read_text(encoding="utf-8"))

    errors = check_drift(schema, args.bundle)
    if errors:
        for error in errors:
            print(f"ERROR: {error}", file=sys.stderr)
        print(f"OKF schema drift check failed with {len(errors)} error(s).", file=sys.stderr)
        return 1

    table_count = sum(
        1
        for table in schema["tables"]
        if not str(table["name"]).startswith("__EFMigrations")
        and not str(table["name"]).startswith("sqlite_")
    )
    print(f"OKF bundle matches live SQLite schema ({table_count} tables).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
