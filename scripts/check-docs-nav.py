#!/usr/bin/env python3
"""Checks that the documentation's menu (nav in mkdocs.yml) and the pages in docs/ match.

`zensical build --strict` checks links between pages but not the menu. This fails when a page isn't in nav, when nav
names a page that doesn't exist (or that exclude_docs leaves out), and when nav lists a page twice.

Run it with the Python that has docs/requirements.txt installed: python scripts/check-docs-nav.py
"""

import sys
from collections import Counter
from pathlib import Path

import yaml
from pathspec import GitIgnoreSpec

ROOT = Path(__file__).resolve().parent.parent


class Loader(yaml.SafeLoader):
    """Reads mkdocs.yml without acting on its !ENV and !!python/name tags, which nav doesn't use."""


Loader.add_multi_constructor("", lambda loader, suffix, node: None)


def nav_pages(item):
    """Every page under a nav entry: a path, a {title: entry} pair or a list of entries. Outside links are skipped."""
    if isinstance(item, str):
        if "://" not in item:
            yield item
    elif isinstance(item, dict):
        for child in item.values():
            yield from nav_pages(child)
    elif isinstance(item, list):
        for child in item:
            yield from nav_pages(child)


def main():
    config = yaml.load((ROOT / "mkdocs.yml").read_text(encoding="utf-8"), Loader)
    docs = ROOT / "docs"
    excluded = GitIgnoreSpec.from_lines(config.get("exclude_docs", "").splitlines())
    pages = {path.relative_to(docs).as_posix() for path in docs.rglob("*.md")}
    pages = {page for page in pages if not excluded.match_file(page)}
    listed = Counter(nav_pages(config["nav"]))

    problems = [f"docs/{page} isn't in nav: add a line for it." for page in sorted(pages - listed.keys())]
    problems += [f"nav lists {page}, but docs/ has no such page." for page in sorted(listed.keys() - pages)]
    problems += [f"nav lists {page} {count} times." for page, count in sorted(listed.items()) if count > 1]
    if problems:
        print("The menu in mkdocs.yml doesn't match the pages in docs/:", file=sys.stderr)
        for problem in problems:
            print(f"  {problem}", file=sys.stderr)
        return 1

    print(f"nav ok, {len(pages)} pages")
    return 0


if __name__ == "__main__":
    sys.exit(main())
