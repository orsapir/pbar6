import concurrent.futures, json, random, statistics, time, urllib.request
es = "http://localhost:9200"
def ask(method, path, body=None, raw=None):
    data = raw.encode() if raw is not None else json.dumps(body).encode() if body is not None else None
    request = urllib.request.Request(f"{es}/{path}", data=data, method=method, headers={"Content-Type": "application/x-ndjson" if raw is not None else "application/json"})
    return json.loads(urllib.request.urlopen(request, timeout=300).read())
def fill(names, each):
    for number, name in enumerate(names):
        ask("PUT", name, {"settings": {"number_of_shards": 1, "number_of_replicas": 0, "refresh_interval": "-1"}, "mappings": {"properties": {"orderId": {"type": "long"}, "text": {"type": "keyword"}}}, "aliases": {"read-orders": {}}})
        lines = []
        for position in range(each):
            order = number * each + position
            lines.append(json.dumps({"index": {"_id": str(order)}}) + "\n" + json.dumps({"orderId": order, "text": f"some text of the order {order}"}) + "\n")
        ask("POST", f"{name}/_bulk?refresh=true", raw="".join(lines))
def everywhere(ids, names):
    return ask("POST", "_mget", {"docs": [{"_index": name, "_id": one} for name in names for one in ids]})
def find_first(ids, names):
    hits = ask("POST", "read-orders/_search", {"size": 2 * len(ids), "_source": False, "track_total_hits": False, "query": {"ids": {"values": ids}}})["hits"]["hits"]
    return ask("POST", "_mget", {"docs": [{"_index": hit["_index"], "_id": hit["_id"]} for hit in hits]})
def measure(way, names, each, parallel):
    def once(_):
        start = random.randrange(len(names) * each - 1000)
        ids = [str(one) for one in range(start, start + 1000)]
        began = time.time(); answer = way(ids, names); took = time.time() - began
        assert sum(1 for doc in answer["docs"] if doc.get("found")) == 1000
        return took
    began = time.time()
    with concurrent.futures.ThreadPoolExecutor(parallel) as pool: times = list(pool.map(once, range(parallel * 6)))
    return statistics.median(times), parallel * 6 * 1000 / (time.time() - began)
names = []
for count in (5, 20, 60, 120):
    more = [f"orders-{number:03}" for number in range(len(names), count)]
    fresh = len(names)
    for number, name in enumerate(more):
        ask("PUT", name, {"settings": {"number_of_shards": 1, "number_of_replicas": 0}, "mappings": {"properties": {"orderId": {"type": "long"}, "text": {"type": "keyword"}}}, "aliases": {"read-orders": {}}})
        ask("POST", f"{name}/_bulk?refresh=true", raw="".join(json.dumps({"index": {"_id": str(order)}}) + "\n" + json.dumps({"orderId": order, "text": f"some text of the order {order}"}) + "\n" for order in range((fresh + number) * 5000, (fresh + number + 1) * 5000)))
    names += more
    for parallel in (1, 8):
        for title, way in (("ask every index", everywhere), ("find it first ", find_first)):
            median, speed = measure(way, names, 5000, parallel)
            print(f"{count:4} indices, {parallel} at once, {title}: {median * 1000:7.0f} ms for 1,000 IDs, {speed:9,.0f} IDs a second", flush=True)
