"""Cross-check both opening players against their checkpoints and the checked-out balance."""
import json
import math
from pathlib import Path


BALANCE = Path(__file__).resolve().parents[3] / "Client/Assets/StreamingAssets/Balance/generated"


def expected():
    def load(name):
        return json.loads((BALANCE / (name + ".json")).read_text(encoding="utf-8-sig"))

    grades = {str(a["alienId"]): a["grade"] for a in load("alien-spec")}
    costs = next(r for r in load("summon-balance")["summons"]
                 if r["modeId"] == "COOP_STANDARD" and r["summonType"] == "KIDNAP" and r["enabled"])
    monsters = {m["monsterId"]: m for m in load("monster-spec")["monsters"] if m["enabled"]}
    spawns = load("wave-spawn")["spawns"]
    waves = {r["wave"]: r for r in load("wave-spec")["waves"] if r["modeId"] == "COOP_STANDARD" and r["enabled"]}
    planet = next(p for p in load("planet-battle-balance")["planets"] if p["mapId"] == "NEPTUNE" and p["enabled"])
    plan = {}
    for i in range(1, 11):
        wave = waves[i]
        count = gold = hp = 0
        for r in spawns:
            if r["spawnGroupId"] != wave["spawnGroupId"]:
                continue
            m = monsters[r["monsterId"]]
            n = {"BOSS_SHARED": 1, "EACH_FIELD": 2}[r["lanePolicy"]] * r["spawnCountPerField"]
            count += n
            gold += n * m["killGold"]
            hp += n * m["baseHp"] * wave["hpMultiplier"] * planet["hpMultiplier"] * (
                planet["bossHpMultiplier"] if r["lanePolicy"] == "BOSS_SHARED" else 1)
        if not count or wave["isBossWave"] != (i == 10):
            raise ValueError("Review the opening scenario for the new catalog")
        plan[i] = count, gold, round(hp, 1)
    injector_types = {r["mutationType"] for r in load("injector-pool")
                      if r["poolId"] == "BATTLE_INJECTOR_POOL" and r["poolActive"] and r["weight"] > 0}
    return plan, grades, costs, injector_types


def board(value, grades, count, spent, earned, prev, allow_merge, injector_types):
    uses, wallet, debit, raw = value.split(":")
    cells = raw.split(",")
    if (len(cells) != 24 or int(uses) != count or int(debit) != spent or int(wallet) != 500 + earned - spent):
        raise ValueError("Board size, Kidnap count or wallet mismatch")
    units = injectors = material = 0
    for cell in cells:
        if cell == "-":
            continue
        if cell.startswith("I"):
            if cell[1:] not in injector_types:
                raise ValueError("Unknown Injector")
            injectors += 1
            continue
        alien, grade = cell.split("/")
        if alien not in grades or grades[alien] != {"0": "NORMAL", "1": "EPIC", "2": "UNIQUE"}.get(grade):
            raise ValueError("Unknown Alien or grade")
        units += 1
        material += 2 ** int(grade)  # All purchases start at Normal, each promotion consumes two units.
    if material + injectors != count:
        raise ValueError("Inventory does not match Kidnaps and merges")
    merges = count - units - injectors
    if not 0 <= merges - prev <= int(allow_merge):
        raise ValueError("Unexpected number of merged slots")
    return dict(gold=int(wallet), spent=spent, units=units, injectors=injectors, merges=merges)


def verify_opening(folder, meta):
    name, mode = meta["session"], meta["openingRun"]
    if (mode not in ("Normal", "Growth") or meta["map"] != "NEPTUNE" or meta["wave"] != 1
            or any(meta.get(k) for k in ("windowTiming", "windowCapture", "windowRun"))):
        raise ValueError("Invalid opening session")
    roles = ("host", "client")
    for role in roles:
        for suffix, wanted in (("ready", name + mode), ("cleared", name)):
            if (folder / f"{role}-window-{suffix}.txt").read_text(encoding="utf-8") != wanted:
                raise ValueError("Foreign opening marker")
    plan, grades, costs, injector_types = expected()
    log = (folder / "host.log").read_text(encoding="utf-8", errors="replace")
    for command in ("[Fusion] Mutation Injector applied:", "[FusionKidnapBoardView] move slot=",
                    "[FusionKidnapBoardView] swap slot="):
        if command in log:
            raise ValueError(f"Unexpected input during opening comparison: {command}")
    samples = [dict(pair.split("=") for pair in line.split("[Opening] result ", 1)[1].split())
               for line in log.splitlines() if "[Opening] result " in line]
    if [int(r["w"]) for r in samples] != list(plan):
        raise ValueError("Missing, repeated or unordered authority results")
    earned = total = 0
    previous = [0, 0]
    prior_cells = None
    results = []
    for index, sample in enumerate(samples, 1):
        kills, reward, hp = plan[index]
        earned += reward
        total += kills
        times = {key: float(sample[key]) for key in ("elapsed", "first", "mean", "max")}
        if (int(sample["kills"]) != kills or int(sample["total"]) != total
                or not math.isclose(float(sample["damage"]), hp, abs_tol=0.11)
                or any(not math.isfinite(v) or v < 0 for v in times.values())):
            raise ValueError(f"Unexpected kill count, damage or times in W{index:03}")
        states = [(folder / f"{role}-window-wave{index:02}.txt").read_text(encoding="utf-8").split("|")
                  for role in roles]
        state = states[0]
        if states[1] != state or len(state) != 5 or state[:3] != [name, mode, str(index)]:
            raise ValueError(f"Opening checkpoint mismatch W{index:03}")
        count = 6 + (2 * (min(9, index) - 1) if mode == "Growth" else 0)
        spent = sum(costs["baseCost"] + k * costs["costIncreasePerUse"] for k in range(count))
        players = [board(value, grades, count, spent, earned, previous[p],
                         mode == "Growth" and 2 <= index <= 9, injector_types)
                   for p, value in enumerate(state[3:])]
        cells = [v.split(":")[-1] for v in state[3:]]
        if (mode == "Normal" or index == 10) and prior_cells is not None and prior_cells != cells:
            raise ValueError("Board changed during a no-input wave")
        prior_cells = cells
        previous = [p["merges"] for p in players]
        results.append(dict(wave=index, kills=kills, damage=hp, **times, players=players))
    for slot, merges in enumerate(previous, 1):
        if (log.count(f"[Fusion] Merge request authorized: slot={slot},") != merges
                or log.count(f"[Fusion] Kidnap request authorized: slot={slot},") != count):
            raise ValueError(f"Missing or unexpected approvals for slot {slot}")
    return {"strategy": mode, "kills": total, "goldPerPlayer": earned, "waves": results}
