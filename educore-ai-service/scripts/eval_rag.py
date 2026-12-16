#!/usr/bin/env python3
"""Offline lexical RAG eval (no paid APIs, no embedding model switch).

Computes Recall@k and MRR over the project-owned synthetic dataset using
token overlap. This is a retrieval baseline, not a claim of model training.
"""

from __future__ import annotations

import json
import re
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DATASET = ROOT / "docs" / "qa" / "rag-eval" / "dataset.json"
TOKEN = re.compile(r"[\w\u0600-\u06FF]+", re.UNICODE)


def tokens(text: str) -> set[str]:
    return {item.lower() for item in TOKEN.findall(text or "")}


def score(query: str, passage: str) -> float:
    q, p = tokens(query), tokens(passage)
    if not q or not p:
        return 0.0
    return len(q & p) / len(q)


def main() -> int:
    started = time.perf_counter()
    data = json.loads(DATASET.read_text(encoding="utf-8"))
    k = int(data.get("k", 3))
    corpus = data["corpus"]
    recalls = []
    rr = []
    refusals_ok = 0
    refusals_n = 0
    for query in data["queries"]:
        ranked = sorted(
            corpus,
            key=lambda passage: score(query["question"], passage["text"]),
            reverse=True,
        )[:k]
        gold = set(query["gold_passage_ids"])
        hits = [item["id"] for item in ranked]
        if query.get("should_refuse"):
            refusals_n += 1
            refusals_ok += int(not gold)
            continue
        hit = next((index + 1 for index, item in enumerate(hits) if item in gold), 0)
        recalls.append(1.0 if hit else 0.0)
        rr.append(0.0 if hit == 0 else 1.0 / hit)
    elapsed_ms = (time.perf_counter() - started) * 1000
    report = {
        "dataset": data["name"],
        "embedding_model": data["embedding_model"],
        "chat_model": data["chat_model"],
        "method": "lexical-overlap-baseline",
        "recall_at_k": sum(recalls) / len(recalls) if recalls else None,
        "mrr": sum(rr) / len(rr) if rr else None,
        "k": k,
        "answerable_queries": len(recalls),
        "refusal_cases": refusals_n,
        "refusal_gold_empty": refusals_ok,
        "elapsed_ms": round(elapsed_ms, 2),
        "note": "Does not call Ollama or paid providers. Dense retrieval not measured here.",
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
