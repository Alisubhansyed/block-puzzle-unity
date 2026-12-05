using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Whole game in one component: builds the camera, board, tray and text from code,
/// so the project needs no hand-made scenes or prefabs.
/// </summary>
public class BlockPuzzleGame : MonoBehaviour
{
    // ---------- Layout ----------
    const int N = 8;                                   // board is N x N
    static readonly Vector2 BoardCenter = new Vector2(0f, 1.5f);
    const float TrayY = -5f;
    static readonly float[] TrayX = { -3f, 0f, 3f };
    const float TrayScale = 0.5f;
    const float DragLift = 2.2f;                       // keep the piece above the finger

    // ---------- Colors ----------
    static readonly Color Background = new Color(0.09f, 0.11f, 0.20f);
    static readonly Color EmptyCell = new Color(0.17f, 0.20f, 0.33f);
    static readonly Color[] Palette =
    {
        new Color(0.98f, 0.36f, 0.36f), // red
        new Color(1.00f, 0.66f, 0.22f), // orange
        new Color(0.99f, 0.86f, 0.30f), // yellow
        new Color(0.36f, 0.85f, 0.45f), // green
        new Color(0.30f, 0.72f, 0.98f), // blue
        new Color(0.62f, 0.46f, 0.98f), // purple
        new Color(0.98f, 0.48f, 0.80f), // pink
    };

    // ---------- Shapes (cells, bottom-left = 0,0) ----------
    static readonly Vector2Int[][] Shapes =
    {
        new[] { V(0,0) },
        new[] { V(0,0), V(1,0) },
        new[] { V(0,0), V(0,1) },
        new[] { V(0,0), V(1,0), V(2,0) },
        new[] { V(0,0), V(0,1), V(0,2) },
        new[] { V(0,0), V(1,0), V(2,0), V(3,0) },
        new[] { V(0,0), V(0,1), V(0,2), V(0,3) },
        new[] { V(0,0), V(1,0), V(2,0), V(3,0), V(4,0) },
        new[] { V(0,0), V(0,1), V(0,2), V(0,3), V(0,4) },
        new[] { V(0,0), V(1,0), V(0,1), V(1,1) },                                        // 2x2
        new[] { V(0,0), V(1,0), V(2,0), V(0,1), V(1,1), V(2,1), V(0,2), V(1,2), V(2,2) }, // 3x3
        new[] { V(0,0), V(1,0), V(0,1) },                                                // small corners
        new[] { V(0,0), V(1,0), V(1,1) },
        new[] { V(0,1), V(1,1), V(0,0) },
        new[] { V(0,1), V(1,1), V(1,0) },
        new[] { V(0,0), V(0,1), V(0,2), V(1,0) },                                        // L
        new[] { V(0,0), V(1,0), V(1,1), V(1,2) },                                        // J
        new[] { V(0,0), V(1,0), V(2,0), V(1,1) },                                        // T
        new[] { V(0,0), V(1,0), V(1,1), V(2,1) },                                        // S
        new[] { V(0,1), V(1,1), V(1,0), V(2,0) },                                        // Z
    };
    static Vector2Int V(int x, int y) => new Vector2Int(x, y);

    class Piece
    {
        public Vector2Int[] cells;
        public Vector2 center;          // shape center in cell units
        public Color color;
        public GameObject root;
        public List<SpriteRenderer> renderers = new List<SpriteRenderer>();
    }

    // ---------- State ----------
    int[,] board = new int[N, N];                       // -1 empty, otherwise palette index
    float[,] flash = new float[N, N];                   // clear animation timer
    SpriteRenderer[,] cellViews = new SpriteRenderer[N, N];
    Piece[] tray = new Piece[3];
    Piece dragging;
    int draggingSlot = -1;
    int score, best;
    bool gameOver;

    Camera cam;
    Sprite square;
    TextMesh scoreText, bestText, centerText;

    // =====================================================================
    void Start()
    {
        Application.targetFrameRate = 60;
        best = PlayerPrefs.GetInt("best", 0);

        square = MakeSquareSprite();
        SetupCamera();
        BuildBoard();

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        scoreText = MakeText(font, new Vector2(0f, 7.2f), 90, Color.white);
        bestText = MakeText(font, new Vector2(0f, 6.2f), 45, new Color(1f, 0.85f, 0.4f));
        centerText = MakeText(font, new Vector2(0f, 1.5f), 70, Color.white);

        NewGame();
    }

    void NewGame()
    {
        for (int x = 0; x < N; x++)
            for (int y = 0; y < N; y++) { board[x, y] = -1; flash[x, y] = 0f; }

        for (int i = 0; i < tray.Length; i++) { DestroyPiece(tray[i]); tray[i] = null; }
        score = 0;
        gameOver = false;
        centerText.text = "";
        RefillTray();
        UpdateTexts();
    }

    // =====================================================================
    void Update()
    {
        FitCamera();

        Vector2 world = cam.ScreenToWorldPoint(Input.mousePosition);

        if (gameOver)
        {
            if (Input.GetMouseButtonDown(0)) NewGame();
            RefreshBoard(null, Vector2Int.zero, false);
            return;
        }

        if (Input.GetMouseButtonDown(0)) TryPickUp(world);

        Vector2Int origin = Vector2Int.zero;
        bool canPlace = false;

        if (dragging != null)
        {
            Vector2 pos = world + Vector2.up * DragLift;
            dragging.root.transform.position = pos;
            origin = SnapOrigin(dragging, pos);
            canPlace = Fits(dragging, origin);

            if (Input.GetMouseButtonUp(0))
            {
                if (canPlace) Place(dragging, origin);
                else ReturnToTray(dragging, draggingSlot);
                dragging = null;
                draggingSlot = -1;
                canPlace = false;
            }
        }

        RefreshBoard(dragging, origin, canPlace);
    }

    // ---------- Input ----------
    void TryPickUp(Vector2 world)
    {
        for (int i = 0; i < tray.Length; i++)
        {
            if (tray[i] == null) continue;
            if (Mathf.Abs(world.x - TrayX[i]) < 1.5f && Mathf.Abs(world.y - TrayY) < 1.5f)
            {
                dragging = tray[i];
                draggingSlot = i;
                dragging.root.transform.localScale = Vector3.one;
                SetSorting(dragging, 10);
                return;
            }
        }
    }

    Vector2Int SnapOrigin(Piece p, Vector2 rootPos)
    {
        float half = (N - 1) / 2f;
        int ox = Mathf.RoundToInt(rootPos.x - p.center.x - BoardCenter.x + half);
        int oy = Mathf.RoundToInt(rootPos.y - p.center.y - BoardCenter.y + half);
        return new Vector2Int(ox, oy);
    }

    // ---------- Rules ----------
    bool Fits(Piece p, Vector2Int origin)
    {
        foreach (var c in p.cells)
        {
            int x = origin.x + c.x, y = origin.y + c.y;
            if (x < 0 || y < 0 || x >= N || y >= N || board[x, y] != -1) return false;
        }
        return true;
    }

    bool FitsAnywhere(Piece p)
    {
        for (int x = 0; x < N; x++)
            for (int y = 0; y < N; y++)
                if (Fits(p, new Vector2Int(x, y))) return true;
        return false;
    }

    void Place(Piece p, Vector2Int origin)
    {
        int colorIndex = System.Array.IndexOf(Palette, p.color);
        foreach (var c in p.cells) board[origin.x + c.x, origin.y + c.y] = colorIndex;
        score += p.cells.Length;

        tray[draggingSlot] = null;
        DestroyPiece(p);

        ClearLines();

        bool trayEmpty = true;
        foreach (var t in tray) if (t != null) trayEmpty = false;
        if (trayEmpty) RefillTray();

        CheckGameOver();
        UpdateTexts();
    }

    void ClearLines()
    {
        var rows = new List<int>();
        var cols = new List<int>();
        for (int i = 0; i < N; i++)
        {
            bool fullRow = true, fullCol = true;
            for (int j = 0; j < N; j++)
            {
                if (board[j, i] == -1) fullRow = false;
                if (board[i, j] == -1) fullCol = false;
            }
            if (fullRow) rows.Add(i);
            if (fullCol) cols.Add(i);
        }

        foreach (int y in rows) for (int x = 0; x < N; x++) { board[x, y] = -1; flash[x, y] = 1f; }
        foreach (int x in cols) for (int y = 0; y < N; y++) { board[x, y] = -1; flash[x, y] = 1f; }

        int lines = rows.Count + cols.Count;
        if (lines > 0) score += 10 * lines * lines;    // combo bonus: 1→10, 2→40, 3→90...
    }

    void CheckGameOver()
    {
        bool anyFits = false;
        foreach (var t in tray)
        {
            if (t == null) continue;
            bool fits = FitsAnywhere(t);
            Tint(t, fits ? 1f : 0.35f);
            if (fits) anyFits = true;
        }

        if (!anyFits)
        {
            gameOver = true;
            if (score > best) { best = score; PlayerPrefs.SetInt("best", best); PlayerPrefs.Save(); }
            centerText.text = "GAME OVER\n<size=40>tap to play again</size>";
            centerText.richText = true;
        }
    }

    // ---------- Tray ----------
    void RefillTray()
    {
        for (int i = 0; i < tray.Length; i++)
        {
            var shape = Shapes[Random.Range(0, Shapes.Length)];
            var color = Palette[Random.Range(0, Palette.Length)];
            tray[i] = CreatePiece(shape, color);
            ReturnToTray(tray[i], i);
        }
    }

    void ReturnToTray(Piece p, int slot)
    {
        p.root.transform.position = new Vector3(TrayX[slot], TrayY, 0f);
        p.root.transform.localScale = Vector3.one * TrayScale;
        SetSorting(p, 5);
    }

    Piece CreatePiece(Vector2Int[] shape, Color color)
    {
        var p = new Piece { cells = shape, color = color, root = new GameObject("Piece") };
        int maxX = 0, maxY = 0;
        foreach (var c in shape) { maxX = Mathf.Max(maxX, c.x); maxY = Mathf.Max(maxY, c.y); }
        p.center = new Vector2(maxX / 2f, maxY / 2f);

        foreach (var c in shape)
        {
            var sr = MakeBlock(p.root.transform, new Vector2(c.x - p.center.x, c.y - p.center.y), color, 5);
            p.renderers.Add(sr);
        }
        return p;
    }

    void DestroyPiece(Piece p)
    {
        if (p != null && p.root != null) Destroy(p.root);
    }

    void SetSorting(Piece p, int order)
    {
        foreach (var r in p.renderers) r.sortingOrder = order;
    }

    void Tint(Piece p, float alpha)
    {
        var c = p.color; c.a = alpha;
        foreach (var r in p.renderers) r.color = c;
    }

    // ---------- Rendering ----------
    void BuildBoard()
    {
        // Board backing panel
        var panel = MakeBlock(transform, BoardCenter, new Color(0.12f, 0.14f, 0.25f), -1);
        panel.transform.localScale = Vector3.one * (N + 0.4f);

        float half = (N - 1) / 2f;
        for (int x = 0; x < N; x++)
            for (int y = 0; y < N; y++)
                cellViews[x, y] = MakeBlock(transform,
                    BoardCenter + new Vector2(x - half, y - half), EmptyCell, 0);
    }

    void RefreshBoard(Piece preview, Vector2Int origin, bool canPlace)
    {
        for (int x = 0; x < N; x++)
            for (int y = 0; y < N; y++)
            {
                Color c = board[x, y] == -1 ? EmptyCell : Palette[board[x, y]];
                if (flash[x, y] > 0f)
                {
                    c = Color.Lerp(c, Color.white, flash[x, y]);
                    flash[x, y] = Mathf.Max(0f, flash[x, y] - Time.deltaTime * 4f);
                }
                cellViews[x, y].color = c;
            }

        if (preview != null && canPlace)
        {
            foreach (var cell in preview.cells)
                cellViews[origin.x + cell.x, origin.y + cell.y].color =
                    Color.Lerp(EmptyCell, preview.color, 0.45f);
        }
    }

    void UpdateTexts()
    {
        scoreText.text = score.ToString();
        bestText.text = "BEST " + Mathf.Max(best, score);
    }

    SpriteRenderer MakeBlock(Transform parent, Vector2 localPos, Color color, int order)
    {
        var go = new GameObject("Block");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    TextMesh MakeText(Font font, Vector2 pos, int size, Color color)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.fontSize = size;
        tm.characterSize = 0.1f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = 20;
        return tm;
    }

    /// <summary>A 1x1 world-unit rounded square with a small transparent gap around it.</summary>
    static Sprite MakeSquareSprite()
    {
        const int size = 64, pad = 3, radius = 10;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int ix = Mathf.Clamp(x, pad + radius, size - 1 - pad - radius);
                int iy = Mathf.Clamp(y, pad + radius, size - 1 - pad - radius);
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(ix, iy));
                byte a = (byte)(Mathf.Clamp01(radius + 0.5f - d) * 255);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    // ---------- Camera ----------
    void SetupCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
        }
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Background;
        cam.transform.position = new Vector3(0f, 0.5f, -10f);
        FitCamera();
    }

    void FitCamera()
    {
        // Show at least x in [-4.8, 4.8] and y in [-7, 8] on any screen shape.
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        cam.orthographicSize = Mathf.Max(7.6f, 4.8f / aspect);
    }
}
