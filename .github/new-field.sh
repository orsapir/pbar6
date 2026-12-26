#!/usr/bin/env bash
# The question of the user, on a real Elasticsearch: a new version of the inserter writes a new field, and all old documents need it too.
set -uo pipefail
es=http://localhost:9200
ask() { curl -sS -H 'Content-Type: application/json' "$@"; }
say() { printf '\n######## %s\n' "$*"; }
pbar() { env -u CLAUDECODE bash pbar.sh "$@" 2>&1 | cut -c1-420; }
without() { ask "$es/read-orders/_count" -d '{"query":{"bool":{"must_not":{"exists":{"field":"weightInKilos"}}}}}' | python3 -c 'import json,sys; print(json.load(sys.stdin)["count"], "documents without weightInKilos")'; }

env -u CLAUDECODE bash pbar.sh playground 20000 > playground.log 2>&1 &
playground=$!
for try in $(seq 1 120); do grep -q READY playground.log && break; sleep 2; done
tail -1 playground.log | cut -c1-120

python3 - <<'END'
import json, pathlib
place = json.loads(pathlib.Path("config/places/laptop.json").read_text())
place["dataSources"]["search"]["connection"] = "http://localhost:9200"
place["indices"]["orders"]["names"] = [{"pattern": "orders-{version}-{yyyy}-{mm}"}]
place["indices"]["orders"]["schemas"] = {"v4": {}}
pathlib.Path("config/places/real.json").write_text(json.dumps(place, indent=2))
END

say "Twelve monthly indices. The oldest is strict, the next one is read-only, and only the newest knows the new field"
python3 - <<'END'
import json, sqlite3, urllib.request
es = "http://localhost:9200"
def ask(method, path, body):
    request = urllib.request.Request(f"{es}/{path}", data=body.encode(), method=method, headers={"Content-Type": "application/json"})
    return json.loads(urllib.request.urlopen(request).read())
db = sqlite3.connect("file:laptop-data/orders.db?mode=ro", uri=True)
rows = db.execute("select ORDER_ID, PRODUCT_ID, KIND, AMOUNT, CREATED_AT, WEIGHT_IN_GRAMS from ORDERS join PRODUCTS using (PRODUCT_ID) order by ORDER_ID").fetchall()
months = {}
for order, product, kind, amount, created, grams in rows:
    document = {"orderId": order, "productId": product, "kind": kind, "amount": amount, "createdAt": created.replace(" ", "T") + "Z"}
    if created >= "2026-12-20": document["weightInKilos"] = grams / 1000
    months.setdefault(created[:7], []).append((order, document))
fields = {"orderId": {"type": "long"}, "productId": {"type": "long"}, "kind": {"type": "keyword"}, "amount": {"type": "double"}, "createdAt": {"type": "date"}}
for place, (month, documents) in enumerate(sorted(months.items())):
    name = f"orders-v4-{month}"
    mappings = {"properties": dict(fields)}
    if place == 0: mappings["dynamic"] = "strict"
    if place == len(months) - 1: mappings["properties"]["weightInKilos"] = {"type": "float"}
    ask("PUT", name, json.dumps({"settings": {"number_of_replicas": 0, "number_of_shards": 1}, "mappings": mappings, "aliases": {"read-orders": {}}}))
    answer = ask("POST", "_bulk?refresh=true", "".join(json.dumps({"index": {"_index": name, "_id": str(order)}}) + "\n" + json.dumps(document) + "\n" for order, document in documents))
    assert not answer["errors"], answer["items"][0]
    if place == 1: ask("PUT", f"{name}/_settings", json.dumps({"index.blocks.write": True}))
    print(name, len(documents), "strict" if place == 0 else "read-only" if place == 1 else "")
END
without

say "What does pbar say about the fields?"
pbar orders-weight fields --on real

say "All of time without preparing the old indices"
pbar orders-weight run --on real --everything --full --first 100 | tail -32
ask "$es/orders-v4-2026-0*/_mapping/field/weightInKilos" | cut -c1-500; echo
without

say "The owner of the indices adds the field, and opens the closed one"
for month in 01 02 03 04 05 06 07 08 09 10 11; do ask -X PUT "$es/orders-v4-2026-$month/_mapping" -d '{"properties":{"weightInKilos":{"type":"float"}}}' > /dev/null; done
ask -X PUT "$es/orders-v4-2026-02/_settings" -d '{"index.blocks.write": false}'; echo
pbar orders-weight fields --on real

say "Is the rule the one of the new version? Its own documents must be right already"
pbar orders-weight rehearse --on real --from 2026-12-20 --until 2026-12-27

say "All of time"
pbar orders-weight run --on real --everything --full --new | tail -40
without
ask "$es/orders-v4-2026-01/_search" -d '{"size":2,"sort":["orderId"]}' | python3 -c 'import json,sys; [print(hit["_index"], hit["_source"]) for hit in json.load(sys.stdin)["hits"]["hits"]]'
ask "$es/orders-*/_mapping/field/weightInKilos" | python3 -c 'import json,sys; print("types:", {next(iter(index["mappings"]["weightInKilos"]["mapping"].values()))["type"] for index in json.load(sys.stdin).values()})'

say "Once more: is everything right already?"
pbar orders-weight run --on real --everything --new | tail -8
kill $playground
