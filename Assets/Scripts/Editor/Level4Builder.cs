#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// Собирает сцену Level 4 по ASCII-карте (см. Map ниже).
// Запуск: меню Tools > Platformer Hero > Build Level 4.
// Сборку можно запускать повторно: всё сгенерированное в прошлый раз удаляется.
//
// Легенда карты (1 символ = 1 тайл 16x16, верхняя строка — верх уровня):
//   #  красный кирпич (стены/пол)        =  платформа из тёмного камня
//   T  потолок тоннеля (тёмный камень)   L  лестница
//   ~  магма                              V  пустота (убивает)
//   P  старт игрока                       F  финиш
//   C  вишня                              ^  шипы
//   K  золотой ключ                       k  серебряный ключ
//   D  люк «Закрыто» (золотой ключ)       d  люк «Тоже закрыто» (серебряный ключ)
//   S  фальшивая стена секретной комнаты  E  NPC-пасхалка (Ninja Frog)
//   X  верхняя точка дробилки Spike Head  O  точка подвеса маятника
//   M / N  начало / конец пути горизонтальной платформы
public static class Level4Builder
{
    private const string ScenePath = "Assets/Scenes/Level 4.unity";
    private const string SpritesDir = "Assets/Level 4/Sprites";
    private const string TilesDir = "Assets/Pixel Adventure 1/Assets/Terrain/Tiles";
    private const string PackDir = "Assets/Pixel Adventure 1/Assets";
    private const string ContentRootName = "Level 4 Content";

    private static readonly string[] Map =
    {
        "...........................................#############################",
        "...........................................#############################",
        "##.........................................#############################",
        "##.........................................#############################",
        "##.........................................#############################",
        "##.........................................#############################",
        "##.........................................#############################",
        "##.........................................############......O.......###",
        "##.........................................############..............###",
        "##..P.....L................................############..............###",
        "##########L................................############..............###",
        "##########L................................TTTTTTTTTTTT..............###",
        "##........L..........................................................###",
        "##........L.............................###############..............###",
        "##........L.............................##########################..####",
        "##........L...........................==##########################..####",
        "##........L......................C......######....X...X...X...X........#",
        "##........L.....................==......######.........................#",
        "##........L.............................######.........................#",
        "##........L..........................===######.........................#",
        "##...C....L.............................######.........................#",
        "##..===...L....M...........N.....===....#..C.S.........................#",
        "##........L.............................#....S.........................#",
        "##############................##........#.ECCS.K.......................#",
        "##############~~~~~~~~~~~~~~~~##........############################DDD#",
        ".............###################........############################...#",
        "........................................#.......X......................#",
        "........................................#..............................#",
        "........................................#..............................#",
        "........................................#..............................#",
        "........................................#..............................#",
        "........................................#..............................#",
        "........................................#k.^^.........C.....^^^^.......#",
        "........................................############################ddd#",
        "........................................############################...#",
        "........................................#..............................#",
        "........................................#..............................#",
        "........................................#..............................#",
        "........................................#..............C...............#",
        "........................................#..............................#",
        "........................................#..............................#",
        "........................................#....F........^^^^....^^^^.....#",
        "........................................################################",
        "VVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVV################################",
    };

    // Сейф-зона (декоративная рамка из бирюзового камня): колонки и строки карты
    private static readonly RectInt SafeZone = new RectInt(51, 27, 6, 6);
    // Внутреннее пространство замка (колонки, строки карты), где рисуется тёмная стена-фон:
    // нижняя часть с тремя ярусами и верхняя — тоннель с комнатой маятника
    private static readonly RectInt[] CastleInterior = { new RectInt(41, 14, 30, 28), new RectInt(43, 7, 28, 7) };
    // Видимая область уровня для камеры (мировые координаты)
    private static readonly Vector2 CameraBoundsMin = new Vector2(-2f, -1f);
    private static readonly Vector2 CameraBoundsMax = new Vector2(72f, 44f);

    // Секретная комната (вычисляется по карте в начале сборки)
    private static RectInt secretRoom;

    private static int W => Map[0].Length;
    private static int H => Map.Length;

    [MenuItem("Tools/Platformer Hero/Build Level 4")]
    public static void Build()
    {
        ValidateMap();
        secretRoom = FindSecretRoom();
        AssetDatabase.Refresh();

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        ConfigureSprites();

        if (!File.Exists(ScenePath))
        {
            AssetDatabase.CopyAsset("Assets/Scenes/Level 3.unity", ScenePath);
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var ctx = new BuildContext();
        ctx.Load();

        ClearOldContent(scene, ctx);
        PaintTilemaps(ctx);
        BuildBackground(ctx);
        BuildObjects(ctx);
        SetupPlayer(ctx);
        SetupSceneDressing(ctx);
        SetupHud(ctx);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddToBuildSettings();

        Debug.Log("[Level4Builder] Level 4 built and saved: " + ScenePath);
    }

    // ---------------------------------------------------------------- assets

    private class BuildContext
    {
        public Transform root;
        public Grid grid;
        public Tilemap terrain, background, overBackground;
        public int ground;

        public GameObject spikes, cherry, finish, movingPlatform;
        public Sprite keyGold, keySilver, ladder, voidFade, pixel, purple;
        public Sprite[] lava, ninjaFrog;
        public Sprite spikeHead, spikedBall, chain;
        public AudioClip music, keySound, doorSound, lockedSound, climbSound, secretSound;
        public Font font;
        public Tilemap secretWall;

        public void Load()
        {
            ground = LayerMask.NameToLayer("Ground");

            spikes = LoadPrefab("Spikes");
            cherry = LoadPrefab("Cherry");
            finish = LoadPrefab("Finish");
            movingPlatform = LoadPrefab("Moving Platform");

            keyGold = LoadSprite(SpritesDir + "/Key_Gold.png");
            keySilver = LoadSprite(SpritesDir + "/Key_Silver.png");
            ladder = LoadSprite(SpritesDir + "/Ladder.png");
            voidFade = LoadSprite(SpritesDir + "/Void.png");
            pixel = LoadSprite(SpritesDir + "/Pixel.png");
            purple = LoadSprite(SpritesDir + "/Background_Purple.png");
            lava = new[] { 0, 1, 2 }.Select(i => LoadSprite(SpritesDir + "/Lava_" + i + ".png")).ToArray();

            ninjaFrog = LoadSheet(PackDir + "/Main Characters/Ninja Frog/Idle (32x32).png");
            spikeHead = LoadSprite(PackDir + "/Traps/Spike Head/Idle.png");
            spikedBall = LoadSprite(PackDir + "/Traps/Spiked Ball/Spiked Ball.png");
            chain = LoadSprite(PackDir + "/Traps/Spiked Ball/Chain.png");

            music = LoadClip("Assets/CasualGameBGM05/BGM_04.wav");
            keySound = LoadClip("Assets/CasualGameSounds/DM-CGS-28.wav");
            doorSound = LoadClip("Assets/CasualGameSounds/DM-CGS-36.wav");
            lockedSound = LoadClip("Assets/CasualGameSounds/DM-CGS-03.wav");
            climbSound = LoadClip("Assets/CasualGameSounds/DM-CGS-14.wav");
            secretSound = LoadClip("Assets/CasualGameSounds/DM-CGS-08.wav");

            font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/PressStart2P-Regular.ttf");
        }

        private static GameObject LoadPrefab(string name) =>
            Require(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + name + ".prefab"), name);

        private static Sprite LoadSprite(string path) =>
            Require(AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(), path);

        private static AudioClip LoadClip(string path) =>
            Require(AssetDatabase.LoadAssetAtPath<AudioClip>(path), path);

        private static Sprite[] LoadSheet(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1)))
                .ToArray();

        private static T Require<T>(T asset, string what) where T : Object
        {
            if (asset == null)
            {
                throw new System.Exception("[Level4Builder] Missing asset: " + what);
            }
            return asset;
        }
    }

    private static TileBase TerrainTile(int index)
    {
        var tile = AssetDatabase.LoadAssetAtPath<TileBase>($"{TilesDir}/Terrain (16x16) 1_{index}.asset");
        if (tile == null)
        {
            throw new System.Exception("[Level4Builder] Missing terrain tile " + index);
        }
        return tile;
    }

    private static Sprite TileSprite(int index) => ((Tile)TerrainTile(index)).sprite;

    // Сгенерированные спрайты уровня: пиксель-арт 16 px = 1 юнит, без сглаживания, с повтором для Tiled-режима
    private static void ConfigureSprites()
    {
        foreach (string path in Directory.GetFiles(SpritesDir, "*.png"))
        {
            string assetPath = path.Replace('\\', '/');
            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer))
            {
                continue;
            }

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            bool changed = importer.textureType != TextureImporterType.Sprite
                || importer.spriteImportMode != SpriteImportMode.Single
                || importer.spritePixelsPerUnit != 16f
                || importer.filterMode != FilterMode.Point
                || importer.textureCompression != TextureImporterCompression.Uncompressed
                || importer.wrapMode != TextureWrapMode.Repeat
                || settings.spriteMeshType != SpriteMeshType.FullRect;

            if (!changed)
            {
                continue;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
    }

    // ---------------------------------------------------------------- map helpers

    private static void ValidateMap()
    {
        for (int r = 0; r < H; r++)
        {
            if (Map[r].Length != W)
            {
                throw new System.Exception($"[Level4Builder] Map row {r} has length {Map[r].Length}, expected {W}");
            }
        }
    }

    private static char At(int x, int r) => x < 0 || x >= W || r < 0 || r >= H ? '.' : Map[r][x];

    private static bool IsSolid(char c) => c == '#' || c == '=' || c == 'T';

    // Нижняя граница клетки (x, r) в мировых координатах
    private static float Bottom(int r) => H - 1 - r;

    private static Vector3 CellCenter(int x, int r) => new Vector3(x + 0.5f, Bottom(r) + 0.5f, 0f);

    // Позиция объекта ростом 2 юнита с pivot по центру, стоящего на полу клетки
    private static Vector3 Standing(int x, int r) => new Vector3(x + 0.5f, Bottom(r) + 1f, 0f);

    private static Vector3Int TileCell(int x, int r) => new Vector3Int(x, H - 1 - r, 0);

    private static IEnumerable<(int x, int r)> Find(char c)
    {
        for (int r = 0; r < H; r++)
        {
            for (int x = 0; x < W; x++)
            {
                if (Map[r][x] == c)
                {
                    yield return (x, r);
                }
            }
        }
    }

    // Горизонтальные отрезки из одинаковых символов: (начало, конец, строка)
    private static IEnumerable<(int x0, int x1, int r)> HorizontalRuns(char c)
    {
        for (int r = 0; r < H; r++)
        {
            for (int x = 0; x < W; x++)
            {
                if (Map[r][x] != c || At(x - 1, r) == c)
                {
                    continue;
                }
                int end = x;
                while (At(end + 1, r) == c)
                {
                    end++;
                }
                yield return (x, end, r);
            }
        }
    }

    private static IEnumerable<(int x, int r0, int r1)> VerticalRuns(char c)
    {
        for (int x = 0; x < W; x++)
        {
            for (int r = 0; r < H; r++)
            {
                if (Map[r][x] != c || At(x, r - 1) == c)
                {
                    continue;
                }
                int end = r;
                while (At(x, end + 1) == c)
                {
                    end++;
                }
                yield return (x, r, end);
            }
        }
    }

    // ---------------------------------------------------------------- scene setup

    private static void ClearOldContent(Scene scene, BuildContext ctx)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            string n = go.name;
            bool generatedOrOld = n == ContentRootName || n == "Traps" || n == "Collectibles"
                || n.StartsWith("Moving Platform") || go.GetComponent<Finish>() != null;
            if (generatedOrOld)
            {
                Object.DestroyImmediate(go);
            }
        }

        ctx.grid = Object.FindObjectOfType<Grid>();
        ResetTransform(ctx.grid.transform);
        foreach (Tilemap tm in ctx.grid.GetComponentsInChildren<Tilemap>(true))
        {
            // В Level 3 тайлмап Background был сдвинут на -6.98 по X: тайлы должны совпадать с сеткой карты
            ResetTransform(tm.transform);
            switch (tm.name)
            {
                case "Terrain": ctx.terrain = tm; break;
                case "Background": ctx.background = tm; break;
                case "Over Background": ctx.overBackground = tm; break;
                default: Object.DestroyImmediate(tm.gameObject); continue;
            }
            tm.ClearAllTiles();
        }

        ctx.root = new GameObject(ContentRootName).transform;
    }

    private static void ResetTransform(Transform t)
    {
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
    }

    private static Transform Group(BuildContext ctx, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(ctx.root, false);
        return go.transform;
    }

    private static GameObject MakeSprite(string name, Transform parent, Vector3 pos, Sprite sprite, int order = 0)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        return go;
    }

    private static GameObject TiledSprite(string name, Transform parent, Vector3 center, Sprite sprite, Vector2 size, int order)
    {
        GameObject go = MakeSprite(name, parent, center, sprite, order);
        var sr = go.GetComponent<SpriteRenderer>();
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;
        sr.size = size;
        return go;
    }

    private static GameObject Prefab(GameObject prefab, Transform parent, Vector3 pos, string name = null)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = pos;
        if (name != null)
        {
            go.name = name;
        }
        return go;
    }

    private static void Set(Object target, string field, System.Action<SerializedProperty> apply)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null)
        {
            throw new System.Exception($"[Level4Builder] {target.GetType().Name} has no field '{field}'");
        }
        apply(p);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetRef(Object target, string field, Object value) => Set(target, field, p => p.objectReferenceValue = value);
    private static void SetFloat(Object target, string field, float value) => Set(target, field, p => p.floatValue = value);
    private static void SetEnum(Object target, string field, int value) => Set(target, field, p => p.enumValueIndex = value);

    private static void SetRefs(Object target, string field, Object[] values) => Set(target, field, p =>
    {
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    });

    // ---------------------------------------------------------------- tilemaps

    private static readonly int[,] Brick = { { 60, 61, 62 }, { 79, 80, 81 }, { 93, 94, 95 } };

    private static void PaintTilemaps(BuildContext ctx)
    {
        for (int r = 0; r < H; r++)
        {
            for (int x = 0; x < W; x++)
            {
                char c = Map[r][x];
                switch (c)
                {
                    case '#':
                        ctx.terrain.SetTile(TileCell(x, r), TerrainTile(BrickTile(x, r)));
                        break;
                    case '=':
                        // Верхний ряд рамки из тёмного камня: левый край / середина / правый край
                        ctx.terrain.SetTile(TileCell(x, r), TerrainTile(RunTile(x, r, c, 0, 1, 2)));
                        break;
                    case 'T':
                        // Нижний ряд той же рамки — потолок тоннеля
                        ctx.terrain.SetTile(TileCell(x, r), TerrainTile(RunTile(x, r, c, 34, 35, 36)));
                        break;
                }
            }
        }

        // Фон замка: тёмная каменная кладка, местами с маленькими кирпичиками
        for (int r = 0; r < H; r++)
        {
            for (int x = 0; x < W; x++)
            {
                if (IsBackdrop(x, r))
                {
                    ctx.background.SetTile(TileCell(x, r), TerrainTile(18));
                }
            }
        }
        for (int r = 0; r < H - 1; r += 5)
        {
            for (int x = r % 3; x < W - 1; x += 7)
            {
                bool free = IsBackdrop(x, r) && IsBackdrop(x + 1, r) && IsBackdrop(x, r + 1) && IsBackdrop(x + 1, r + 1);
                if (!free)
                {
                    continue;
                }
                ctx.background.SetTile(TileCell(x, r), TerrainTile(3));
                ctx.background.SetTile(TileCell(x + 1, r), TerrainTile(4));
                ctx.background.SetTile(TileCell(x, r + 1), TerrainTile(20));
                ctx.background.SetTile(TileCell(x + 1, r + 1), TerrainTile(21));
            }
        }

        // Сейф-зона: рамка из бирюзового камня (не использовалась в уровнях 1-3)
        for (int r = SafeZone.yMin; r < SafeZone.yMax; r++)
        {
            for (int x = SafeZone.xMin; x < SafeZone.xMax; x++)
            {
                int row = r == SafeZone.yMin ? 0 : r == SafeZone.yMax - 1 ? 2 : 1;
                int col = x == SafeZone.xMin ? 0 : x == SafeZone.xMax - 1 ? 2 : 1;
                int[,] teal = { { 96, 97, 98 }, { 114, 115, 116 }, { 132, 133, 134 } };
                ctx.overBackground.SetTile(TileCell(x, r), TerrainTile(teal[row, col]));
            }
        }

        // Фальшивая стена: отдельный тайлмап без коллайдера поверх игрока. Закрывает всю комнату,
        // чтобы снаружи она выглядела продолжением сплошной кладки
        var secret = new GameObject("Secret Wall");
        secret.transform.SetParent(ctx.grid.transform, false);
        Tilemap secretTm = secret.AddComponent<Tilemap>();
        var secretRenderer = secret.AddComponent<TilemapRenderer>();
        secretRenderer.sortingOrder = 50;
        for (int r = secretRoom.yMin; r < secretRoom.yMax; r++)
        {
            for (int x = secretRoom.xMin; x < secretRoom.xMax; x++)
            {
                secretTm.SetTile(TileCell(x, r), TerrainTile(BrickTile(x, r)));
            }
        }

        ctx.terrain.CompressBounds();
        RegenerateTerrainCollider(ctx.terrain);
        ctx.background.CompressBounds();
        ctx.overBackground.CompressBounds();
        secretTm.CompressBounds();
        ctx.secretWall = secretTm;
    }

    private static int RunTile(int x, int r, char c, int left, int mid, int right)
    {
        bool l = At(x - 1, r) == c, rt = At(x + 1, r) == c;
        return !l && rt ? left : l && !rt ? right : mid;
    }

    // Кирпич в паке нарисован как 9-slice с обводкой по краю блока:
    // край выбираем по соседям, внутри стены — центральный тайл
    private static int BrickTile(int x, int r)
    {
        bool up = LooksLikeBrick(x, r - 1), down = LooksLikeBrick(x, r + 1);
        bool left = LooksLikeBrick(x - 1, r), right = LooksLikeBrick(x + 1, r);
        int row = !up ? 0 : !down ? 2 : 1;
        int col = !left ? 0 : !right ? 2 : 1;
        return Brick[row, col];
    }

    // Фальшивая стена и комната за ней выглядят как часть сплошной кладки
    private static bool LooksLikeBrick(int x, int r) => At(x, r) == '#' || secretRoom.Contains(new Vector2Int(x, r));

    private static bool IsBackdrop(int x, int r) =>
        !IsSolid(At(x, r)) && CastleInterior.Any(rect => rect.Contains(new Vector2Int(x, r)));

    // Комната за фальшивой стеной: клетки 'S' и пустота слева от них до настоящей стены
    private static RectInt FindSecretRoom()
    {
        var cells = Find('S').ToList();
        int wallX = cells[0].x;
        int rTop = cells.Min(c => c.r), rBottom = cells.Max(c => c.r);
        int xLeft = wallX;
        while (!IsSolid(At(xLeft - 1, rBottom)))
        {
            xLeft--;
        }
        return new RectInt(xLeft, rTop, wallX - xLeft + 1, rBottom - rTop + 1);
    }

    // Без этого сцена сохранялась со старой геометрией CompositeCollider2D (от Level 3):
    // коллайдер тайлмапа обновляется только на следующем кадре редактора, уже после сохранения
    private static void RegenerateTerrainCollider(Tilemap terrain)
    {
        var tilemapCollider = terrain.GetComponent<TilemapCollider2D>();
        tilemapCollider.ProcessTilemapChanges();
        var composite = terrain.GetComponent<CompositeCollider2D>();
        if (composite != null)
        {
            composite.GenerateGeometry();
        }
    }

    // ---------------------------------------------------------------- background

    private static void BuildBackground(BuildContext ctx)
    {
        var bgRenderer = ctx.background.GetComponent<TilemapRenderer>();
        Vector2 skySize = CameraBoundsMax - CameraBoundsMin + new Vector2(8f, 8f);
        GameObject sky = TiledSprite("Purple Sky", ctx.root, (CameraBoundsMin + CameraBoundsMax) / 2f, ctx.purple, skySize, -100);
        var sr = sky.GetComponent<SpriteRenderer>();
        sr.sortingLayerID = bgRenderer.sortingLayerID;

        // Пустота (строка 'V'): тёмный градиент, сплошная тьма ниже и смертельная зона.
        // Слева продлеваем за край карты, чтобы с уступов нельзя было «выпасть» мимо неё
        var (vx0, vx1, vr) = HorizontalRuns('V').Single();
        float voidLeft = vx0 - 20f, voidRight = vx1 + 1f, voidTop = Bottom(vr) + 1f;
        float voidCenterX = (voidLeft + voidRight) / 2f, voidWidth = voidRight - voidLeft;
        const float fadeHeight = 7f, darknessHeight = 20f;

        Transform voidGroup = Group(ctx, "Void (Pustota)");
        GameObject fade = MakeSprite("Fade", voidGroup, new Vector3(voidCenterX, voidTop - 1f + fadeHeight / 2f, 0f), ctx.voidFade, 10);
        fade.transform.localScale = new Vector3(voidWidth / ctx.voidFade.bounds.size.x, fadeHeight / ctx.voidFade.bounds.size.y, 1f);
        GameObject solid = MakeSprite("Darkness", voidGroup, new Vector3(voidCenterX, voidTop - 1f - darknessHeight / 2f, 0f), ctx.pixel, 10);
        solid.transform.localScale = new Vector3(voidWidth / ctx.pixel.bounds.size.x, darknessHeight / ctx.pixel.bounds.size.y, 1f);
        solid.GetComponent<SpriteRenderer>().color = new Color32(13, 11, 20, 255);

        var kill = new GameObject("Kill Zone");
        kill.transform.SetParent(voidGroup, false);
        kill.tag = "Trap";
        kill.transform.position = new Vector3(voidCenterX, voidTop - 2f, 0f);
        var box = kill.AddComponent<BoxCollider2D>();
        box.size = new Vector2(voidWidth, 4f);
    }

    // ---------------------------------------------------------------- gameplay objects

    private static void BuildObjects(BuildContext ctx)
    {
        BuildLadders(ctx);
        BuildLava(ctx);
        BuildMovingPlatform(ctx);
        BuildPendulum(ctx);
        BuildCrushers(ctx);
        BuildKeysAndDoors(ctx);
        BuildSecretRoom(ctx);
        BuildHazardsAndCollectibles(ctx);
    }

    private static void BuildLadders(BuildContext ctx)
    {
        Transform group = Group(ctx, "Ladders");
        foreach (var (x, r0, r1) in VerticalRuns('L'))
        {
            // Верхняя клетка 'L' торчит над площадкой выхода; триггер заканчивается на уровне площадки,
            // чтобы наверху игрок останавливался вровень с полом и мог сойти в сторону
            int height = r1 - r0 + 1;
            var center = new Vector3(x + 0.5f, Bottom(r1) + height / 2f, 0f);
            GameObject ladder = TiledSprite("Ladder", group, center, ctx.ladder, new Vector2(1f, height), -1);
            var box = ladder.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            float triggerHeight = height - 1 + 0.1f;
            box.size = new Vector2(1f, triggerHeight);
            box.offset = new Vector2(0f, (triggerHeight - height) / 2f);
            ladder.AddComponent<Ladder>();
        }
    }

    private static void BuildLava(BuildContext ctx)
    {
        Transform group = Group(ctx, "Magma");
        foreach (var (x0, x1, r) in HorizontalRuns('~'))
        {
            int width = x1 - x0 + 1;
            var center = new Vector3(x0 + width / 2f, Bottom(r) + 0.5f, 0f);
            GameObject lava = TiledSprite("Magma", group, center, ctx.lava[0], new Vector2(width, 1f), 2);
            lava.tag = "Trap";
            var box = lava.AddComponent<BoxCollider2D>();
            box.size = new Vector2(width, 0.8f);
            box.offset = new Vector2(0f, -0.1f);
            var flip = lava.AddComponent<SpriteFlipbook>();
            SetRefs(flip, "frames", ctx.lava);
            SetFloat(flip, "framesPerSecond", 4f);
        }
    }

    private static void BuildMovingPlatform(BuildContext ctx)
    {
        var (mx, mr) = Find('M').Single();
        var (nx, nr) = Find('N').Single();

        Transform group = Group(ctx, "Moving Platform (over magma)");
        var wp1 = new GameObject("Waypoint 1");
        wp1.transform.SetParent(group, false);
        wp1.transform.position = CellCenter(mx, mr);
        var wp2 = new GameObject("Waypoint 2");
        wp2.transform.SetParent(group, false);
        wp2.transform.position = CellCenter(nx, nr);

        GameObject platform = Prefab(ctx.movingPlatform, group, wp1.transform.position);
        var follower = platform.GetComponent<WaypointFollower>();
        SetRefs(follower, "waypoints", new Object[] { wp2, wp1 });
        SetFloat(follower, "speed", 2.5f);
    }

    private static void BuildPendulum(BuildContext ctx)
    {
        var (ox, orow) = Find('O').Single();
        const float length = 6f;

        // Точка подвеса — под потолком клетки 'O'
        var pivot = new GameObject("Pendulum");
        pivot.transform.SetParent(ctx.root, false);
        pivot.transform.position = new Vector3(ox + 0.5f, Bottom(orow) + 1f, 0f);
        var pendulum = pivot.AddComponent<Pendulum>();
        SetFloat(pendulum, "amplitude", 60f);
        SetFloat(pendulum, "period", 4f);

        float linkSize = 0.32f;
        float chainScale = linkSize / ctx.chain.bounds.size.y;
        for (float d = 0.2f; d < length - 0.6f; d += linkSize)
        {
            GameObject link = MakeSprite("Chain", pivot.transform, Vector3.zero, ctx.chain, 1);
            link.transform.localPosition = new Vector3(0f, -d, 0f);
            link.transform.localScale = Vector3.one * chainScale;
        }

        GameObject ball = MakeSprite("Spiked Ball", pivot.transform, Vector3.zero, ctx.spikedBall, 3);
        ball.transform.localPosition = new Vector3(0f, -length, 0f);
        ball.tag = "Trap";
        var circle = ball.AddComponent<CircleCollider2D>();
        circle.radius = 0.72f;
        var rb = ball.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        var rotate = ball.AddComponent<Rotate>();
        SetFloat(rotate, "speed", -0.4f);
    }

    private static void BuildCrushers(BuildContext ctx)
    {
        Transform group = Group(ctx, "Spike Head Crushers");
        const float targetHeight = 2.4f;
        float scale = targetHeight / ctx.spikeHead.bounds.size.y;
        float half = targetHeight / 2f;
        float[] startFraction = { 0f, 0.6f, 0.3f, 0.85f, 0.45f };
        float[] speeds = { 4f, 5f, 3.5f, 4.5f, 3f };

        int i = 0;
        foreach (var (x, r) in Find('X'))
        {
            int floorRow = r;
            while (!IsSolid(At(x, floorRow)))
            {
                floorRow++;
            }

            float top = Bottom(r) + 1f - half - 0.05f;
            float bottom = Bottom(floorRow) + 1f + half;
            float cx = x + 0.5f;

            Transform holder = new GameObject("Crusher " + (i + 1)).transform;
            holder.SetParent(group, false);
            var up = new GameObject("Waypoint Top");
            up.transform.SetParent(holder, false);
            up.transform.position = new Vector3(cx, top, 0f);
            var down = new GameObject("Waypoint Bottom");
            down.transform.SetParent(holder, false);
            down.transform.position = new Vector3(cx, bottom, 0f);

            float f = startFraction[i % startFraction.Length];
            GameObject head = MakeSprite("Spike Head", holder, new Vector3(cx, Mathf.Lerp(top, bottom, f), 0f), ctx.spikeHead, 4);
            head.transform.localScale = Vector3.one * scale;
            head.tag = "Trap";
            var box = head.AddComponent<BoxCollider2D>();
            box.size = ctx.spikeHead.bounds.size * 0.85f;
            var rb = head.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;

            var follower = head.AddComponent<WaypointFollower>();
            SetRefs(follower, "waypoints", i % 2 == 0 ? new Object[] { down, up } : new Object[] { up, down });
            SetFloat(follower, "speed", speeds[i % speeds.Length]);
            i++;
        }
    }

    private static void BuildKeysAndDoors(BuildContext ctx)
    {
        Transform group = Group(ctx, "Keys & Doors");

        CreateKey(ctx, group, 'K', KeyColor.Gold, ctx.keyGold);
        CreateKey(ctx, group, 'k', KeyColor.Silver, ctx.keySilver);

        // Золотой люк — из золотых блоков, серебряный — из серого металла
        CreateDoor(ctx, group, 'D', KeyColor.Gold, "Door Gold (Zakryto)", new[] { 110, 111, 112 }, ctx.keyGold);
        CreateDoor(ctx, group, 'd', KeyColor.Silver, "Door Silver (Tozhe zakryto)", new[] { 56, 57, 58 }, ctx.keySilver);
    }

    private static void CreateKey(BuildContext ctx, Transform parent, char glyph, KeyColor color, Sprite sprite)
    {
        var (x, r) = Find(glyph).Single();
        GameObject key = MakeSprite("Key " + color, parent, CellCenter(x, r), sprite, 5);
        var circle = key.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = 0.45f;
        var k = key.AddComponent<Key>();
        SetEnum(k, "color", (int)color);
        SetRef(k, "pickupSound", ctx.keySound);
    }

    private static void CreateDoor(BuildContext ctx, Transform parent, char glyph, KeyColor color, string name, int[] tiles, Sprite keyIcon)
    {
        var (x0, x1, r) = HorizontalRuns(glyph).Single();
        int width = x1 - x0 + 1;

        var door = new GameObject(name);
        door.transform.SetParent(parent, false);
        door.transform.position = new Vector3(x0 + width / 2f, Bottom(r) + 0.5f, 0f);
        door.layer = ctx.ground;

        for (int i = 0; i < width; i++)
        {
            int t = i == 0 ? tiles[0] : i == width - 1 ? tiles[2] : tiles[1];
            GameObject part = MakeSprite("Part", door.transform, new Vector3(x0 + i + 0.5f, Bottom(r) + 0.5f, 0f), TileSprite(t), 1);
            part.layer = ctx.ground;
        }

        // Подсказка: какой ключ нужен
        GameObject hint = MakeSprite("Key Hint", door.transform, door.transform.position, keyIcon, 2);
        hint.transform.localScale = Vector3.one * 0.7f;
        hint.GetComponent<SpriteRenderer>().color = new Color(1f, 1f, 1f, 0.75f);

        var box = door.AddComponent<BoxCollider2D>();
        box.size = new Vector2(width, 1f);

        var keyDoor = door.AddComponent<KeyDoor>();
        SetEnum(keyDoor, "requiredKey", (int)color);
        SetRef(keyDoor, "openSound", ctx.doorSound);
        SetRef(keyDoor, "lockedSound", ctx.lockedSound);
    }

    private static void BuildSecretRoom(BuildContext ctx)
    {
        Transform group = Group(ctx, "Secret Room (Paskhalka)");

        // Триггер покрывает фальшивую стену и всю комнату за ней
        int xLeft = secretRoom.xMin, rTop = secretRoom.yMin, rBottom = secretRoom.yMax - 1;

        var area = new GameObject("Secret Trigger");
        area.transform.SetParent(group, false);
        int w = secretRoom.width, h = secretRoom.height;
        area.transform.position = new Vector3(xLeft + w / 2f, Bottom(rBottom) + h / 2f, 0f);
        var box = area.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(w, h);

        // Надпись SECRET! над комнатой
        var label = new GameObject("SECRET Label");
        label.transform.SetParent(group, false);
        label.transform.position = new Vector3(xLeft + w / 2f, Bottom(rTop) + 0.6f, 0f);
        TextMesh text = AddLabel(ctx, label, "SECRET!", new Color32(255, 214, 80, 255));

        var secret = area.AddComponent<SecretArea>();
        SetRef(secret, "fakeWall", ctx.secretWall);
        SetRef(secret, "discoverSound", ctx.secretSound);
        SetRef(secret, "revealOnDiscover", text.gameObject);

        // Пасхалка: Ninja Frog, отдыхающий в тайной комнате
        var (ex, er) = Find('E').Single();
        GameObject frog = MakeSprite("Ninja Frog (Easter Egg)", group, Standing(ex, er), ctx.ninjaFrog[0], 1);
        float frogScale = 2f / ctx.ninjaFrog[0].bounds.size.y;
        frog.transform.localScale = Vector3.one * frogScale;
        var flip = frog.AddComponent<SpriteFlipbook>();
        SetRefs(flip, "frames", ctx.ninjaFrog);
        SetFloat(flip, "framesPerSecond", 20f);
    }

    private static TextMesh AddLabel(BuildContext ctx, GameObject go, string value, Color color)
    {
        var text = go.AddComponent<TextMesh>();
        text.text = value;
        text.font = ctx.font;
        text.fontSize = 32;
        text.characterSize = 0.18f;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = color;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = ctx.font.material;
        mr.sortingOrder = 60;
        return text;
    }

    private static void BuildHazardsAndCollectibles(BuildContext ctx)
    {
        Transform traps = Group(ctx, "Spikes");
        foreach (var (x, r) in Find('^'))
        {
            Prefab(ctx.spikes, traps, CellCenter(x, r));
        }

        Transform cherries = Group(ctx, "Collectibles");
        foreach (var (x, r) in Find('C'))
        {
            Prefab(ctx.cherry, cherries, CellCenter(x, r));
        }

        var (fx, fr) = Find('F').Single();
        // Спрайт флага высотой 4 юнита с pivot по центру: ставим его низом на пол
        float flagHeight = ctx.finish.GetComponent<SpriteRenderer>().sprite.bounds.size.y;
        Prefab(ctx.finish, ctx.root, new Vector3(fx + 0.5f, Bottom(fr) + flagHeight / 2f, 0f), "Finish");

        // Подпись сейф-зоны
        var label = new GameObject("SAFE ZONE Label");
        label.transform.SetParent(ctx.root, false);
        label.transform.position = new Vector3(SafeZone.center.x, Bottom(SafeZone.yMin + 1) + 0.5f, 0f);
        AddLabel(ctx, label, "SAFE", new Color32(120, 230, 190, 255));
    }

    // ---------------------------------------------------------------- player, camera, music, HUD

    private static void SetupPlayer(BuildContext ctx)
    {
        PlayerMovement player = Object.FindObjectOfType<PlayerMovement>();
        var (px, pr) = Find('P').Single();
        player.transform.position = Standing(px, pr);

        // Звук шагов по лестнице: отдельный AudioSource на игроке
        AudioSource climb = player.GetComponents<AudioSource>().FirstOrDefault(a => a.clip == ctx.climbSound);
        if (climb == null)
        {
            climb = player.gameObject.AddComponent<AudioSource>();
            climb.clip = ctx.climbSound;
            climb.playOnAwake = false;
            climb.volume = 0.6f;
        }
        SetRef(player, "climbSoundEffect", climb);
    }

    private static void SetupSceneDressing(BuildContext ctx)
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.backgroundColor = new Color32(38, 26, 52, 255);

            // Камера не выходит за пределы уровня; стартует уже в допустимой точке рядом с игроком
            var follow = cam.GetComponent<CameraController>();
            Set(follow, "useBounds", p => p.boolValue = true);
            Set(follow, "boundsMin", p => p.vector2Value = CameraBoundsMin);
            Set(follow, "boundsMax", p => p.vector2Value = CameraBoundsMax);

            var (px, pr) = Find('P').Single();
            Vector3 start = Standing(px, pr);
            float halfH = cam.orthographicSize, halfW = halfH * 16f / 9f;
            start.x = Mathf.Clamp(start.x, CameraBoundsMin.x + halfW, CameraBoundsMax.x - halfW);
            start.y = Mathf.Clamp(start.y, CameraBoundsMin.y + halfH, CameraBoundsMax.y - halfH);
            cam.transform.position = new Vector3(start.x, start.y, cam.transform.position.z);
        }

        foreach (AudioSource source in Object.FindObjectsOfType<AudioSource>())
        {
            if (source.loop && source.playOnAwake && source.GetComponent<PlayerMovement>() == null)
            {
                source.clip = ctx.music;
            }
        }
    }

    private static void SetupHud(BuildContext ctx)
    {
        Canvas canvas = Object.FindObjectOfType<Canvas>();
        Text cherriesText = null;

        foreach (Text t in canvas.GetComponentsInChildren<Text>(true))
        {
            // На тёмно-фиолетовом фоне тёмный текст не читается
            t.color = new Color32(245, 240, 255, 255);
            if (t.name == "Level")
            {
                t.text = "LEVEL 4";
            }
            if (t.name == "Cherries Text")
            {
                cherriesText = t;
            }
        }

        Transform old = canvas.transform.Find("Key Icons");
        if (old != null)
        {
            Object.DestroyImmediate(old.gameObject);
        }

        var holder = new GameObject("Key Icons", typeof(RectTransform));
        var rect = (RectTransform)holder.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        float y = cherriesText != null ? cherriesText.rectTransform.anchoredPosition.y - 38f : -123f;
        rect.anchoredPosition = new Vector2(31f, y);
        rect.sizeDelta = new Vector2(90f, 36f);

        Image gold = KeyIcon(holder.transform, "Gold Key Icon", ctx.keyGold, 0f);
        Image silver = KeyIcon(holder.transform, "Silver Key Icon", ctx.keySilver, 44f);

        var ring = holder.AddComponent<KeyRing>();
        SetRef(ring, "goldIcon", gold);
        SetRef(ring, "silverIcon", silver);
    }

    private static Image KeyIcon(Transform parent, string name, Sprite sprite, float x)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(x, 0f);
        rect.sizeDelta = new Vector2(36f, 36f);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        return image;
    }

    private static void AddToBuildSettings()
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == ScenePath))
        {
            return;
        }

        int index = scenes.FindIndex(s => s.path == "Assets/Scenes/Level 3.unity");
        scenes.Insert(index >= 0 ? index + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
    }
}
#endif
