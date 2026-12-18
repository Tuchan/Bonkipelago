#if MELONLOADER
using Il2Cpp;
using Il2CppActors.Enemies;
#else
using Actors.Enemies;
#endif
using UnityEngine;

namespace Bonkipelago.UI
{
    internal sealed class UnlockPreviews : IDisposable
    {
        private readonly Dictionary<string, Texture> _icons = new();
        private readonly Dictionary<string, Material> _materials = new();
        private readonly Dictionary<string, Mesh> _models = new();
        private readonly Dictionary<string, SkinData> _skins = new();
        private readonly Dictionary<string, RenderTexture> _renders;
        private UnlockPreviewCamera _camera;

        private static Texture2D _fogIcon;
        private static bool _loadingFogIcon;

        internal UnlockPreviews(Dictionary<string, RenderTexture> renders)
        {
            _renders = renders;
            foreach (var map in Cache.FindAllObjects<MapData>())
            {
                _icons["Map - " + map.eMap] = map.mapIconBig;
                _icons["Progressive Tier - " + map.eMap] = map.mapIconBig;
            }
        }

        internal UnlockPreviews(bool showSkins, Dictionary<string, RenderTexture> renders) : this(renders)
        {
            foreach (var texture in Cache.FindAllObjects<Texture2D>())
                _icons.TryAdd(texture.name, texture);
            foreach (var shop in Cache.FindAllObjects<ShopItemData>())
                if (ItemNames.Has("shop", shop.eShopItem.ToString()))
                    _icons[ItemNames.Shop(shop.eShopItem.ToString())] = shop.icon;
            if (showSkins)
                foreach (var skin in Cache.FindAllObjects<SkinData>())
                    _skins[skin.name] = skin;
        }

        private void FindModels()
        {
            foreach (var material in Cache.FindAllObjects<Material>())
            {
                var name = material.name;
                if (name is not ("m_chest" or "m_chestFree" or "m_chestFreeCrypt" or "m_chest_ghost" or "m_key_crypt"
                    or "m_potSmall" or "m_potBig_Silver" or "m_tumbleweed 1" or "m_energyAltar" or "m_greedShrine"
                    or "m_maoi" or "m_balance" or "m_magnetShrine" or "m_cursedShrine" or "m_challengeShrine 1"
                    or "m_microwave1" or "m_microwave2" or "m_microwave3" or "m_microwave4"
                    or "ShadyGuyCommon" or "ShadyGuyRare" or "ShadyGuyEpic" or "ShadyGuyLegendary"))
                    continue;
                if (name == "m_chest" && !IsChestMaterial(material)) continue;
                if (material.shaderKeywords.Contains("_MK_COLOR_GRADING")) continue;
                _materials.TryAdd(name, material);
            }

            foreach (var renderer in Cache.FindAllObjects<Renderer>())
            {
                var material = renderer.sharedMaterial;
                if (material == null) continue;
                var name = material.name;
                if (_models.ContainsKey(name) || !_materials.TryGetValue(name, out var source)) continue;
                if (name == "m_chest" && material.mainTexture != source.mainTexture) continue;
                var mesh = renderer.TryCast<SkinnedMeshRenderer>()?.sharedMesh ?? renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh != null)
                    _models.Add(name, mesh);
            }
        }

        internal Texture Get(string name)
        {
            try
            {
                var texture = Resolve(name);
                if (texture != null) return texture;
            }
            catch (Exception error)
            {
                Log.Warning($"Cannot preview {name}: {error.Message}");
            }
            return Icon("icon_question");
        }

        internal Texture Resolve(string name)
        {
            if (name.StartsWith("Skin - ", StringComparison.Ordinal))
            {
                var id = ItemNames.Resolve("skins", name.Substring("Skin - ".Length));
                if (!_skins.TryGetValue(id, out var skin)) return null;
                if (Data.CharacterData.TryGetValue(skin.character, out var character))
                    return Pose(character.prefab, skin.materials, id) ?? skin.icon;
                return skin.icon;
            }

            if (IsFogItem(name)) return GetFogIcon();
            if (name == "Shrine Upgrade - Elite Spawn")
                return Enemy(EEnemy.MinibossPig);
            if (name.StartsWith("Shrine Upgrade - ", StringComparison.Ordinal))
                return StatIcon(name.Substring("Shrine Upgrade - ".Length)) ?? Model("m_energyAltar");

            return name switch
            {
                "Unlock - Chests" or "Chest - Normal" or "Filler - Chest" => Model("m_chest") ?? Icon("psd_Chest"),
                "Chest - Free" => Model("m_chestFree") ?? Icon("psd_Chest"),
                "Chest - Crypt" => Model("m_chestFreeCrypt") ?? Icon("ItemCryptKey"),
                "Chest - Ghost" => Model("m_chest", "m_chest_ghost") ?? Icon("ItemGhost"),
                ArchipelagoChests.UpgradeItem => ArchipelagoChest() ?? Model("m_chest") ?? Icon("psd_Chest"),
                "Unlock - Crypt" => Model("m_key_crypt") ?? Icon("ItemCryptKey"),
                "Unlock - Pots" or "Pot - Normal" => Model("m_potSmall") ?? Icon("ItemPot"),
                "Pot - Silver" => Model("m_potBig_Silver") ?? Icon("Silver2"),
                "Filler - Gold" => AtlasIcon("psd_EmojiOne", 4, 0, 0),
                "Filler - Silver" => AtlasIcon("psd_EmojiOne", 4, 2, 2),
                "Unlock - Tumbleweeds" => Model("m_tumbleweed 1"),
                "Unlock - Shrines" or "Filler - Shrine" => Model("m_energyAltar") ?? Icon("ZapIcon"),
                "Unlock - Moai" or "Filler - Moai" => Model("m_maoi"),
                "Unlock - Balance Shrine" => Model("m_balance") ?? Icon("Balance Tome"),
                "Unlock - Shrine of Succ" => Model("m_magnetShrine") ?? Pickup(10),
                "Unlock - Greed Shrine" or "Trap - Greed Shrine" => Model("m_greedShrine"),
                "Unlock - Challenge Shrine" => Model("m_challengeShrine 1") ?? Icon("Challenges1"),
                "Unlock - Boss Curse Shrine" or "Trap - Boss Curse" => Model("m_cursedShrine") ?? Icon("Curse"),
                "Unlock - Microwaves" or "Microwave - Common" => Model("m_microwave1") ?? Icon("HatMicrowave"),
                "Microwave - Rare" => Model("m_microwave1", "m_microwave2") ?? Icon("HatMicrowave"),
                "Microwave - Epic" => Model("m_microwave1", "m_microwave3") ?? Icon("HatMicrowave"),
                "Microwave - Legendary" => Model("m_microwave1", "m_microwave4") ?? Icon("HatMicrowave"),
                "Unlock - Shady Guy" or "Shady Guy - Black" => Shady("Common") ?? Icon("HatShadyBlack"),
                "Shady Guy - Blue" => Shady("Rare") ?? Icon("HatShadyBlue"),
                "Shady Guy - Pink" => Shady("Epic") ?? Icon("HatShadyPink"),
                "Shady Guy - Gold" => Shady("Legendary") ?? Icon("HatShadyGold"),
                "Powerup - Haste" => Pickup(0),
                "Powerup - Stonks" or "Trap - Lose Money" => Pickup(3),
                "Powerup - Rage" => Pickup(5),
                "Powerup - Shield" => Pickup(7),
                "Powerup - Nuke" => Pickup(8),
                "Powerup - Time Freeze" => Pickup(9),
                "Powerup - Magnet" => Pickup(10),
                "Powerup - Health" => Pickup(12, 4),
                "Trap - Slow Player" => Icon("ItemIceCube"),
                "Trap - Swarm Spawn" => EnemyGroup("Goblin swarm", EEnemy.Goblin, EEnemy.Goblin, EEnemy.Goblin),
                "Trap - Enemy Speedup" => Icon("SpeedTome"),
                "Trap - Random Warp" => Icon("BlackHole"),
                "Trap - Disable Jump" => Icon("ItemFeathers"),
                "Trap - Tornado Spawn" => Icon("Tornado"),
                "Trap - Miniboss Spawn" => Enemy(EEnemy.MinibossGolem),
                "Trap - Remove Item" => Icon("Banish2"),
                ItemNames.WeaponSlot => Icon("Shop - Weapon Slots"),
                ItemNames.TomeSlot => Icon("Shop - Tome Slots"),
                "Starting Item - Common" or "Starting Slot - Common" => Model("m_chest", "Common"),
                "Starting Item - Rare" or "Starting Slot - Rare" => Model("m_chest", "Rare"),
                "Starting Item - Epic" or "Starting Slot - Epic" => Model("m_chest", "Epic"),
                "Starting Item - Legendary" or "Starting Slot - Legendary" => Model("m_chest", "Legendary"),
                _ => Icon(name)
            };
        }

        private Texture Icon(string name) => _icons.GetValueOrDefault(name);

        private Texture StatIcon(string stat) => Icon(stat switch
        {
            "Max HP" => "HealthTome",
            "HP Regen" => "RegenerationTome",
            "Shield" => "ShieldTome",
            "Thorns" => "Retaliation",
            "Armor" => "ArmorTome",
            "Evasion" => "EvasionTome",
            "Size" => "SizeTome",
            "Duration" => "DurationTome",
            "Projectile Speed" => "ProjectileSpeedTOme",
            "Damage" => "DamageTome",
            "Attack Speed" => "CooldownTome",
            "Projectile Count" => "QuantityTome",
            "Lifesteal" => "BloodTOme",
            "Crit Chance" => "PrecisionTome",
            "Crit Damage" => "ItemTacticalGoggles",
            "Elite Damage" => "ItemBossBuster",
            "Knockback" => "KnockbackTome",
            "Move Speed" => "SpeedTome",
            "Jump Height" => "ItemTurboSocks",
            "Extra Jumps" => "ItemFeathers",
            "Pickup Range" => "AttractionTome",
            "Luck" => "LuckTome",
            "Gold Gain" => "GoldenTome",
            "XP Gain" => "XpTome",
            "Powerup Multiplier" => "ItemBattery",
            "Powerup Chance" => "ItemLightningOrb",
            "Difficulty" => "CursedTome",
            _ => "ZapIcon"
        });

        internal static bool IsFogItem(string name) =>
            name is "Unlock - Fog" or "Progressive - Fog" or "Trap - Map Fog";

        private static Texture2D GetFogIcon()
        {
            if (_fogIcon == null && !_loadingFogIcon)
            {
                _loadingFogIcon = true;
                Utils.LoadTextureFromAssetBundleAsync("assets/map_fog.png", texture =>
                {
                    _loadingFogIcon = false;
                    if (texture == null) return;
                    _fogIcon = texture;
                    UnlocksOther.RefreshFogIcons(texture);
                });
            }

            return _fogIcon;
        }

        private Texture Pickup(int column, int row = 5) => AtlasIcon("atlas_emojis_PSD", 16, column, row);

        private Texture AtlasIcon(string name, int grid, int column, int row)
        {
            var key = $"{name} {column},{row}";
            if (_renders.TryGetValue(key, out var cached)) return cached;
            var atlas = Icon(name);
            if (atlas == null) return null;
            var size = atlas.width / grid;
            var target = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32);
            target.name = key;
            target.filterMode = FilterMode.Point;
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(atlas, target, Vector2.one / grid, new Vector2(column, grid - 1 - row) / grid);
                return _renders[key] = target;
            }
            catch
            {
                UnityEngine.Object.Destroy(target);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        private static (Mesh Mesh, Material[] Materials) EnemyPose(EEnemy id, float phase)
        {
            if (Data.EnemyData == null || !Data.EnemyData.TryGetValue(id, out var enemy) || enemy.material == null)
                return default;
            var animations = enemy.animation?.Animations;
            if (animations == null || animations.Count == 0) return default;
            var frames = animations[0].Meshes;
            if (frames == null || frames.Count == 0) return default;
            var mesh = frames[(int)(frames.Count * phase)];
            if (id == EEnemy.Bush)
            {
                var leaves = Cache.FindAllObjects<Material>().FirstOrDefault(m => m.name == "m_george_leaf_default");
                if (leaves != null) return (mesh, new[] { enemy.material, leaves });
            }
            return (mesh, new[] { enemy.material });
        }

        internal Texture Enemy(EEnemy id)
        {
            var key = id.ToString();
            if (_renders.TryGetValue(key, out var cached)) return cached;
            var (pose, materials) = EnemyPose(id, 0.5f);
            if (pose == null) return null;
            _camera ??= new UnlockPreviewCamera();
            return _renders[key] = id switch
            {
                EEnemy.MinibossPig or EEnemy.Ghostham => _camera.RenderEnemy(pose, materials, 140, zoom: 1.1f, lift: 0.06f),
                EEnemy.MinibossGolem or EEnemy.MinibossGolemSand => _camera.RenderEnemy(pose, materials, 210),
                EEnemy.Wisp or EEnemy.Tumblebone or EEnemy.Head => _camera.RenderEnemy(pose, materials, 200, zoom: 0.9f),
                EEnemy.Bandit or EEnemy.Bush => _camera.RenderEnemy(pose, materials, 200, zoom: 0.94f, lift: 0.05f),
                _ => _camera.RenderEnemy(pose, materials, 200)
            };
        }

        internal Texture EnemyGroup(string key, params EEnemy[] enemies)
        {
            if (_renders.TryGetValue(key, out var cached)) return cached;
            var poses = new (Mesh Mesh, Material[] Materials)[enemies.Length];
            for (var i = 0; i < enemies.Length; i++)
            {
                poses[i] = EnemyPose(enemies[i], (float)i / enemies.Length);
                if (poses[i].Mesh == null) return null;
            }
            _camera ??= new UnlockPreviewCamera();
            return _renders[key] = _camera.RenderGroup(poses);
        }

        private Texture Shady(string rarity)
        {
            var vendor = Cache.FindAllObjects<InteractableShadyGuy>()
                .Select(x => x.transform.root)
                .FirstOrDefault(root => root.name == "ShadyGuy");
            if (vendor == null) return null;
            var key = "ShadyGuy" + rarity;
            if (_materials.Count == 0) FindModels();
            return _materials.TryGetValue(key, out var material) ? Pose(vendor.gameObject, new[] { material }, key) : null;
        }

        private Texture Pose(GameObject prefab, Material[] materials, string key)
        {
            if (_renders.TryGetValue(key, out var cached)) return cached;
            if (prefab == null || materials == null || materials.Length == 0) return null;
            _camera ??= new UnlockPreviewCamera();
            var mesh = _camera.IdleMesh(prefab);
            if (mesh == null) return null;
            return _renders[key] = _camera.Render(mesh, materials);
        }

        private static bool IsChestMaterial(Material material) =>
            material != null && material.name == "m_chest" && material.mainTexture?.name == "t_chest_normal";

        internal static RenderTexture RenderArchipelagoChest()
        {
            var mesh = ArchipelagoChests.PreviewMesh;
            var albedo = ArchipelagoChests.PreviewTexture;
            if (mesh == null || albedo == null) return null;
            var material = Cache.FindAllObjects<Material>()
                .FirstOrDefault(candidate => IsChestMaterial(candidate) && !candidate.shaderKeywords.Contains("_MK_COLOR_GRADING"));
            if (material == null) return null;

            var stock = Cache.FindAllObjects<Renderer>()
                .Where(renderer => IsChestMaterial(renderer.sharedMaterial))
                .Select(renderer => renderer.TryCast<SkinnedMeshRenderer>()?.sharedMesh ?? renderer.GetComponent<MeshFilter>()?.sharedMesh)
                .FirstOrDefault(candidate => candidate != null && candidate.bounds.size.sqrMagnitude > 0);
            if (stock == null) return null;

            using var camera = new UnlockPreviewCamera();
            return camera.Render(mesh, new[] { material }, Color.white, albedo, stock.bounds);
        }

        private Texture ArchipelagoChest()
        {
            var key = ArchipelagoChests.UpgradeItem;
            if (_renders.TryGetValue(key, out var cached)) return cached;
            var preview = RenderArchipelagoChest();
            if (preview != null)
                _renders.Add(key, preview);
            return preview;
        }

        private Texture Model(string source, string variant = null)
        {
            var key = variant ?? source;
            if (_renders.TryGetValue(key, out var cached)) return cached;
            if (_materials.Count == 0) FindModels();
            _camera ??= new UnlockPreviewCamera();
            if (!_models.TryGetValue(source, out var mesh) || !_materials.TryGetValue(source, out var material))
            {
                if (source is "m_greedShrine" or "m_tumbleweed 1" && _materials.TryGetValue("m_challengeShrine 1", out var shaderSource))
                    return _renders[key] = MapModelPreview.Render(_camera, shaderSource, source);
                return null;
            }

            if (_materials.TryGetValue(key, out var alternate))
                material = alternate;
            Color? tint = key switch
            {
                "m_tumbleweed 1" => null,
                "m_chest_ghost" when material.name != key => new Color(0.45f, 1.8f, 2f),
                "Common" => new Color(0.4f, 1.6f, 0.6f),
                "Rare" => new Color(0.45f, 1.2f, 2.5f),
                "Epic" => new Color(1.6f, 0.6f, 2f),
                "Legendary" => new Color(2f, 1.6f, 0.4f),
                _ => Color.white
            };
            return _renders[key] = _camera.Render(mesh, new[] { material }, tint);
        }

        public void Dispose()
        {
            _camera?.Dispose();
        }
    }
}
