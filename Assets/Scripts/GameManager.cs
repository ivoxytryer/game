using System.Collections.Generic;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    // ===== НАСТРОЙКИ ИГРЫ =====
    public const float HalfWidth = 8f;      // половина ширины поля
    public const float HalfHeight = 4.8f;   // верхняя граница поля

    private const float WallThickness = 0.25f;
    private const float PaddleY = -4.1f;
    private const float PaddleWidth = 2.6f;
    private const float PaddleHeight = 0.32f;
    private const float PaddleSpeed = 11f;
    private const float BallSize = 0.4f;
    private const float BallSpeed = 7.5f;
    private const float BallLostY = -5.8f;
    private const int StartLives = 3;

    private const int BrickCols = 11;
    private const int BrickRows = 5;
    private const float BrickW = 1.25f;
    private const float BrickH = 0.42f;
    private const float BrickGap = 0.14f;
    private const float BricksTopY = 3.75f;

    // ===== МНОЖИТЕЛЬ (КОМБО) =====
    private const int BrickPoints = 10;      // базовые очки за кирпич
    private const int MaxMultiplier = 10;     // максимум x5
    private const float PopupLife = 0.8f;    // сколько живёт всплывающее "+20"

    // ===== УРОВНИ И КРЕПКИЕ КИРПИЧИ =====
    private const float LevelSpeedStep = 0.5f; // +0.5 к скорости мяча на каждом новом уровне
    private const int MinToughBricks = 6;      // минимум крепких кирпичей (2 удара) за уровень
    private const int MaxToughBricks = 10;     // Random.Range(6, 10) => от 6 до 9 штук

    private static readonly Color32[] RowColors =
    {
        new Color32(229, 83, 83, 255),   // красный
        new Color32(240, 148, 66, 255),  // оранжевый
        new Color32(240, 210, 84, 255),  // жёлтый
        new Color32(92, 189, 124, 255),  // зелёный
        new Color32(86, 150, 232, 255)   // синий
    };

    private enum State { Ready, Playing, Paused, Lost }

    private struct ScorePopup
    {
        public Vector2 worldPos;
        public string text;
        public float timeLeft;
    }

    private State state = State.Ready;
    private State stateBeforePause = State.Ready;
    private int score;
    private int lives;
    private int combo; // 0 = серия сброшена; 1..MaxMultiplier = текущий множитель
    private int level = 1;

    private Camera cam;
    private Sprite squareSprite;
    private Sprite circleSprite;
    private PhysicsMaterial2D bounceMaterial;

    private Transform paddle;
    private Transform ballTransform;
    private BallController ball;
    private Transform brickRoot;
    private readonly List<Brick> bricks = new List<Brick>();
    private readonly List<ScorePopup> popups = new List<ScorePopup>();

    private GUIStyle scoreStyle, livesStyle, comboStyle, hintStyle, titleStyle, centerStyle;
    private GUIStyle smallStyle, controlsStyle, popupStyle, buttonStyle;
    private float uiScale;

    void Awake()
    {
        Time.timeScale = 1f;

        SetupCamera();

        squareSprite = MakeSquareSprite();
        circleSprite = MakeCircleSprite(32);

        bounceMaterial = new PhysicsMaterial2D("Bounce");
        bounceMaterial.bounciness = 1f;
        bounceMaterial.friction = 0f;

        CreateWalls();
        CreatePaddle();
        CreateBall();

        brickRoot = new GameObject("Bricks").transform;
        SpawnBricks();

        score = 0;
        lives = StartLives;
        combo = 0;
        level = 1;
        popups.Clear();
        state = State.Ready;
        stateBeforePause = State.Ready;
        ball.StopBall();
        ballTransform.position = HoldPosition();
    }

    void OnDestroy()
    {
        // Если выйти из Play Mode на паузе, время должно вернуться в норму.
        Time.timeScale = 1f;
    }

    void SetupCamera()
    {
        cam = Camera.main;

        if (cam == null)
        {
            // Запасной вариант, если в сцене нет Main Camera.
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(24, 28, 38, 255);
            cam.orthographicSize = 5.4f;
        }

        // Позиция, фон, проекция и размер камеры теперь задаются в Inspector.
        // Код только не даёт полю обрезаться на узком экране.
        float needWidth = 2f * (HalfWidth + WallThickness) + 0.8f;
        cam.orthographicSize = Mathf.Max(cam.orthographicSize, needWidth / (2f * cam.aspect));
    }

    Sprite MakeSquareSprite()
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
    }

    Sprite MakeCircleSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size);
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        float radius = size * 0.5f - 1.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                float alpha = Mathf.Clamp01(radius - d + 1f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.filterMode = FilterMode.Bilinear;
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
    }

    GameObject CreateBlock(string name, Vector2 pos, Vector2 size, Color color, Transform parent = null)
    {
        GameObject go = new GameObject(name);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        if (parent != null) go.transform.SetParent(parent, true);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = squareSprite;
        sr.color = color;

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.sharedMaterial = bounceMaterial;
        return go;
    }

    void CreateWalls()
    {
        Color wallColor = new Color32(70, 78, 95, 255);
        float t = WallThickness;
        float outerTop = HalfHeight + t;
        float bottomY = cam.transform.position.y - cam.orthographicSize - 0.5f;
        float sideHeight = outerTop - bottomY;
        float sideCenterY = (outerTop + bottomY) * 0.5f;
        float sideX = HalfWidth + t * 0.5f;

        CreateBlock("Wall_Top", new Vector2(0f, HalfHeight + t * 0.5f), new Vector2(2f * (HalfWidth + t), t), wallColor);
        CreateBlock("Wall_Left", new Vector2(-sideX, sideCenterY), new Vector2(t, sideHeight), wallColor);
        CreateBlock("Wall_Right", new Vector2(sideX, sideCenterY), new Vector2(t, sideHeight), wallColor);
    }

    void CreatePaddle()
    {
        GameObject go = CreateBlock("Paddle", new Vector2(0f, PaddleY),
            new Vector2(PaddleWidth, PaddleHeight), new Color32(235, 235, 235, 255));
        go.GetComponent<SpriteRenderer>().sortingOrder = 1;

        PaddleController pc = go.AddComponent<PaddleController>();
        pc.speed = PaddleSpeed;
        pc.halfWidth = PaddleWidth * 0.5f;
        paddle = go.transform;
    }

    void CreateBall()
    {
        GameObject go = new GameObject("Ball");
        go.transform.position = new Vector3(0f, PaddleY + 0.55f, 0f);
        go.transform.localScale = new Vector3(BallSize, BallSize, 1f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color = Color.white;
        sr.sortingOrder = 2;

        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.radius = 0.5f;
        col.sharedMaterial = bounceMaterial;

        ballTransform = go.transform;
        ball = go.AddComponent<BallController>();
        ball.Init(this, paddle, BallSpeed, PaddleWidth * 0.5f);
    }

    void SpawnBricks()
    {
        float gridWidth = BrickCols * BrickW + (BrickCols - 1) * BrickGap;
        float startX = -gridWidth * 0.5f + BrickW * 0.5f;

        for (int row = 0; row < BrickRows; row++)
        {
            float y = BricksTopY - BrickH * 0.5f - row * (BrickH + BrickGap);
            Color color = RowColors[row % RowColors.Length];

            for (int col = 0; col < BrickCols; col++)
            {
                float x = startX + col * (BrickW + BrickGap);
                GameObject go = CreateBlock("Brick", new Vector2(x, y), new Vector2(BrickW, BrickH), color, brickRoot);
                Brick brick = go.AddComponent<Brick>();
                brick.Init(this);
                bricks.Add(brick);
            }
        }

        // Каждый уровень случайно выбираем 6..9 кирпичей, которые выдерживают 2 удара.
        int toughCount = Random.Range(MinToughBricks, MaxToughBricks);
        for (int i = 0; i < toughCount; i++)
        {
            int j = Random.Range(i, bricks.Count);
            Brick tmp = bricks[i];
            bricks[i] = bricks[j];
            bricks[j] = tmp;
            bricks[i].MakeTough();
        }
    }

    void Update()
    {
        // Пауза на Esc
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (state == State.Paused) Resume();
            else if (state == State.Ready || state == State.Playing) Pause();
            return;
        }

        if (state == State.Paused) return;

        UpdatePopups();

        if (Input.GetKeyDown(KeyCode.R))
        {
            Restart();
            return;
        }

        if (state == State.Ready && Input.GetKeyDown(KeyCode.Space))
        {
            ball.Launch();
            state = State.Playing;
        }

        if (state == State.Playing && ballTransform.position.y < BallLostY)
        {
            LoseLife();
        }
    }

    void LateUpdate()
    {
        if (state == State.Ready || state == State.Lost)
        {
            ballTransform.position = HoldPosition();
        }
    }

    Vector3 HoldPosition()
    {
        return new Vector3(paddle.position.x, PaddleY + 0.55f, 0f);
    }

    void UpdatePopups()
    {
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            ScorePopup p = popups[i];
            p.timeLeft -= Time.deltaTime;

            if (p.timeLeft <= 0f)
            {
                popups.RemoveAt(i);
            }
            else
            {
                popups[i] = p;
            }
        }
    }

    public void Pause()
    {
        stateBeforePause = state;
        state = State.Paused;
        Time.timeScale = 0f;
    }

    public void Resume()
    {
        if (state != State.Paused) return;

        state = stateBeforePause;
        Time.timeScale = 1f;
    }

    // Вызывается из BallController, когда мяч коснулся платформы.
    public void ResetCombo()
    {
        combo = 0;
    }

    void LoseLife()
    {
        lives--;
        combo = 0;
        ball.StopBall();
        ballTransform.position = HoldPosition();
        state = lives > 0 ? State.Ready : State.Lost;
    }

    public void OnBrickDestroyed(Brick brick)
    {
        if (!bricks.Remove(brick)) return; // защита от двойного срабатывания

        // Множитель растёт за каждый кирпич без касания платформы: x1, x2, ... до x5.
        combo = Mathf.Min(combo + 1, MaxMultiplier);
        int points = BrickPoints * combo;
        score += points;

        popups.Add(new ScorePopup
        {
            worldPos = new Vector2(brick.transform.position.x, brick.transform.position.y),
            text = "+" + points,
            timeLeft = PopupLife
        });

        Destroy(brick.gameObject);

        if (bricks.Count == 0)
        {
            NextLevel();
        }
    }

    void NextLevel()
    {
        level++;
        combo = 0;
        ball.StopBall();
        ball.AddSpeed(LevelSpeedStep);
        SpawnBricks();
        paddle.position = new Vector3(0f, PaddleY, 0f);
        ballTransform.position = HoldPosition();
        state = State.Ready;
    }

    public void Restart()
    {
        Time.timeScale = 1f;

        for (int i = brickRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(brickRoot.GetChild(i).gameObject);
        }
        bricks.Clear();
        SpawnBricks();

        score = 0;
        lives = StartLives;
        combo = 0;
        level = 1;
        popups.Clear();

        paddle.position = new Vector3(0f, PaddleY, 0f);
        ball.StopBall();
        ball.ResetSpeed();
        ballTransform.position = HoldPosition();
        stateBeforePause = State.Ready;
        state = State.Ready;
    }

    void OnGUI()
    {
        EnsureStyles();

        float pad = 24f * uiScale;
        float top = pad * 0.7f;

        DrawPopups();

        // Верхний HUD
        GUI.Label(new Rect(pad, top, 420f * uiScale, 40f * uiScale), "SCORE: " + score, scoreStyle);
        GUI.Label(new Rect(Screen.width - pad - 300f * uiScale, top, 300f * uiScale, 40f * uiScale), "LIVES: " + lives, livesStyle);

        comboStyle.normal.textColor = combo > 1 ? new Color(1f, 0.85f, 0.35f) : new Color(1f, 1f, 1f, 0.65f);
        GUI.Label(new Rect(0f, top, Screen.width, 40f * uiScale), "COMBO x" + Mathf.Max(1, combo), comboStyle);

        if (state == State.Ready)
        {
            GUI.Label(new Rect(0f, 62f * uiScale, Screen.width, 36f * uiScale), "LEVEL " + level + "    PRESS SPACE TO LAUNCH", hintStyle);
        }

        // Постоянная подпись управления внизу
        GUI.Label(
            new Rect(0f, Screen.height - 38f * uiScale, Screen.width, 28f * uiScale),
            "A / D - MOVE     SPACE - LAUNCH     ESC - PAUSE     R - RESTART",
            controlsStyle
        );

        if (state == State.Paused)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float pw = 480f * uiScale;
            float ph = 280f * uiScale;
            Rect panel = new Rect((Screen.width - pw) * 0.5f, (Screen.height - ph) * 0.5f, pw, ph);
            DrawPanel(panel);

            GUI.Label(new Rect(panel.x, panel.y + 20f * uiScale, pw, 62f * uiScale), "PAUSED", titleStyle);
            GUI.Label(new Rect(panel.x, panel.y + 84f * uiScale, pw, 36f * uiScale), "Press ESC to resume", centerStyle);

            float bw = 190f * uiScale;
            float bh = 48f * uiScale;
            float by = panel.y + 134f * uiScale;

            if (GUI.Button(new Rect(panel.center.x - bw - 8f * uiScale, by, bw, bh), "RESUME", buttonStyle))
            {
                Resume();
            }
            if (GUI.Button(new Rect(panel.center.x + 8f * uiScale, by, bw, bh), "RESTART", buttonStyle))
            {
                Restart();
            }

            GUI.Label(new Rect(panel.x, panel.y + 198f * uiScale, pw, 26f * uiScale), "A / D - move    SPACE - launch    R - restart", smallStyle);
            GUI.Label(new Rect(panel.x, panel.y + 226f * uiScale, pw, 26f * uiScale), "ESC - resume", smallStyle);
        }
        else if (state == State.Lost)
        {
            float pw = 460f * uiScale;
            float ph = 236f * uiScale;
            Rect panel = new Rect((Screen.width - pw) * 0.5f, (Screen.height - ph) * 0.5f, pw, ph);
            DrawPanel(panel);

            GUI.Label(new Rect(panel.x, panel.y + 20f * uiScale, pw, 62f * uiScale), "GAME OVER", titleStyle);
            GUI.Label(new Rect(panel.x, panel.y + 84f * uiScale, pw, 38f * uiScale), "SCORE: " + score, centerStyle);

            Rect buttonRect = new Rect(panel.center.x - 100f * uiScale, panel.y + 138f * uiScale, 200f * uiScale, 48f * uiScale);
            if (GUI.Button(buttonRect, "RESTART", buttonStyle))
            {
                Restart();
            }

            GUI.Label(new Rect(panel.x, panel.y + 196f * uiScale, pw, 28f * uiScale), "or press R", smallStyle);
        }
    }

    void DrawPopups()
    {
        for (int i = 0; i < popups.Count; i++)
        {
            ScorePopup p = popups[i];
            Vector3 screenPos = cam.WorldToScreenPoint(new Vector3(p.worldPos.x, p.worldPos.y, 0f));
            float guiY = Screen.height - screenPos.y;

            float progress = 1f - Mathf.Clamp01(p.timeLeft / PopupLife);
            float y = guiY - progress * 42f * uiScale;
            float alpha = Mathf.Clamp01(p.timeLeft / 0.3f);

            popupStyle.normal.textColor = new Color(1f, 0.88f, 0.45f, alpha);
            float w = 160f * uiScale;
            GUI.Label(new Rect(screenPos.x - w * 0.5f, y - 16f * uiScale, w, 32f * uiScale), p.text, popupStyle);
        }
    }

    void DrawPanel(Rect panel)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.78f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void EnsureStyles()
    {
        float newScale = Screen.height / 720f;
        if (scoreStyle != null && Mathf.Abs(uiScale - newScale) < 0.0001f) return;
        uiScale = newScale;

        scoreStyle = MakeStyle(26, TextAnchor.MiddleLeft, FontStyle.Bold);
        livesStyle = MakeStyle(26, TextAnchor.MiddleRight, FontStyle.Bold);
        comboStyle = MakeStyle(26, TextAnchor.MiddleCenter, FontStyle.Bold);
        hintStyle = MakeStyle(24, TextAnchor.MiddleCenter, FontStyle.Bold);
        hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
        titleStyle = MakeStyle(52, TextAnchor.MiddleCenter, FontStyle.Bold);
        centerStyle = MakeStyle(26, TextAnchor.MiddleCenter, FontStyle.Bold);
        smallStyle = MakeStyle(18, TextAnchor.MiddleCenter);
        smallStyle.normal.textColor = new Color(1f, 1f, 1f, 0.7f);
        controlsStyle = MakeStyle(18, TextAnchor.MiddleCenter);
        controlsStyle.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
        popupStyle = MakeStyle(22, TextAnchor.MiddleCenter, FontStyle.Bold);

        buttonStyle = new GUIStyle(GUI.skin.button);
        buttonStyle.fontSize = Mathf.RoundToInt(24f * uiScale);
        buttonStyle.fontStyle = FontStyle.Bold;
    }

    GUIStyle MakeStyle(int size, TextAnchor anchor, FontStyle fontStyle = FontStyle.Normal)
    {
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = Mathf.RoundToInt(size * uiScale);
        style.alignment = anchor;
        style.fontStyle = fontStyle;
        style.normal.textColor = Color.white;
        return style;
    }
}