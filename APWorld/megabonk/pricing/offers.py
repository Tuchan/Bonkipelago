from BaseClasses import ItemClassification

def shopOfferData(world) -> list[dict]:
    cached = getattr(world, "shopOfferRows", None)
    if cached is not None:
        return cached
    spread = int(world.options.shop_price_variance)
    rows = []
    extras = getattr(world, "shopExtra", ())
    for index, name in enumerate(getattr(world, "shopLocationNames", ())):
        location = world.get_location(name)
        item = location.item
        if item is None:
            kind = "filler"
        else:
            kind = priceKind(item)
        base = int(getattr(world.options, "shop_price_" + kind))
        if spread:
            price = base + world.random.randint(-spread, spread)
        else:
            price = base
        if price < 0:
            price = 0
        player = ""
        if item is not None:
            player = world.multiworld.get_player_name(item.player)
        if index < len(extras):
            characters = extras[index]
        else:
            characters = 0
        rows.append({
            "name": name,
            "item": item.name if item is not None else "",
            "player": player,
            "squares": world.offerSquares(item),
            "id": location.address,
            "price": price,
            "characters": characters,
        })
    world.shopOfferRows = rows
    return rows

def priceKind(item) -> str:
    classification = item.classification
    if classification & ItemClassification.trap:
        return "filler"
    if classification & ItemClassification.progression:
        return "progression"
    if classification & ItemClassification.useful:
        return "useful"
    return "filler"

def offerSquares(world, item) -> int:
    if item is None or item.player != world.player:
        return 1
    copies = 0
    for pooled in world.multiworld.itempool:
        if pooled.player == world.player and pooled.name == item.name:
            copies += 1
    for owned in world.multiworld.precollected_items[world.player]:
        if owned.name == item.name:
            copies += 1
    if copies > 1:
        return copies
    return 1