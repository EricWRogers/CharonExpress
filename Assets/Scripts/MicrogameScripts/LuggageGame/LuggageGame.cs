using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UnityEngine.InputSystem.InputAction;

public sealed class LuggageGame : MonoBehaviour
{
    [Header("Luggage Prefabs")]
    [Tooltip("Add the different luggage types as separate prefabs.")]
    [SerializeField] private List<LuggagePiece> m_luggagePrefabs =
        new List<LuggagePiece>();

    [Header("Spawn Settings")]
    [SerializeField] private RectTransform m_spawnArea;
    [SerializeField] private float m_spawnSpacing = 12f;

    [Header("Grid Settings")]
    [SerializeField] private RectTransform m_grid;
    [SerializeField] private int m_gridWidth = 5;
    [SerializeField] private int m_gridHeight = 5;
    [SerializeField] private float m_snapTolerance = 0.35f;

    [Header("Random Puzzle Settings")]
    [SerializeField] private bool m_randomizePuzzle = true;
    [SerializeField] private int m_minGridWidth = 4;
    [SerializeField] private int m_maxGridWidth = 6;
    [SerializeField] private int m_minGridHeight = 4;
    [SerializeField] private int m_maxGridHeight = 6;
    [SerializeField] private int m_minPieceCount = 3;
    [SerializeField] private int m_maxPieceCount = 5;
    [SerializeField] private int m_minBlockedCells = 1;
    [SerializeField] private int m_maxBlockedCells = 24;
    [SerializeField] private int m_generationAttempts = 50;
    [SerializeField] private int m_maxSearchNodes = 20000;

    [Header("Grid Appearance")]
    [SerializeField] private float m_cellGap = 4f;
    [SerializeField] private Color m_cellColor =
        new Color(1f, 1f, 1f, 0.2f);
    [SerializeField] private Color m_blockedCellColor =
        new Color(0.15f, 0.15f, 0.15f, 0.9f);

    [Header("Grid Sprites")]
    [SerializeField] private Sprite m_placeableCellSprite;
    [SerializeField] private Sprite m_unplaceableCellSprite;
    [SerializeField] private Sprite m_edgeCellSprite;
    [SerializeField] private Sprite m_cornerCellSprite;

    [Header("Placement Feedback")]
    [SerializeField] private Color m_validPlacementColor =
        new Color(0.2f, 0.9f, 0.35f, 0.65f);
    [SerializeField] private Color m_invalidPlacementColor =
        new Color(0.95f, 0.2f, 0.2f, 0.65f);

    [Header("Controller Settings")]
    [Tooltip("Time between repeated controller movement steps.")]
    [SerializeField] private float m_controllerMoveRepeatDelay = 0.18f;

    [Header("Microgame Settings")]
    [SerializeField] private GameObject m_gameUI;
    [SerializeField] private MicrogameId m_gameID;

    [Header("Game Events")]
    [SerializeField] private UnityEvent m_onPackingCompleted =
        new UnityEvent();

    private readonly List<LuggagePiece> m_pieces =
        new List<LuggagePiece>();

    private readonly List<GameObject> m_gridVisuals =
        new List<GameObject>();

    private readonly List<Vector2Int> m_previewCells =
        new List<Vector2Int>();

    private LuggagePiece[,] m_occupiedGrid;
    private bool[,] m_blockedGrid;
    private Image[,] m_gridImages;
    private RectTransform m_dragLayer;

    private PlayerThings m_inputActions;
    private Vector2 m_navigationInput;
    private float m_nextControllerMoveTime;

    private int m_selectedPieceIndex = -1;
    private LuggagePiece m_controllerPiece;
    private Vector2Int m_controllerGridPosition;

    private bool m_controllerPieceWasPlaced;
    private Vector2Int m_controllerOriginalGridPosition;

    private bool m_isControllerSelecting;
    private bool m_isRunning;
    private bool m_isComplete;

    /// <summary>
    /// Gets whether the luggage puzzle has been completed.
    /// </summary>
    public bool IsComplete => m_isComplete;

    private Vector2 CellSize
    {
        get
        {
            float cellSize = Mathf.Min(
                m_grid.rect.width / (m_gridWidth + 2),
                m_grid.rect.height / (m_gridHeight + 2)
            );

            return new Vector2(cellSize, cellSize);
        }
    }

    private void Awake()
    {
        m_inputActions = new PlayerThings();

        m_inputActions.UI.Navigate.performed += OnNavigate;
        m_inputActions.UI.Navigate.canceled += OnNavigate;
        m_inputActions.UI.Submit.performed += OnSubmit;
        m_inputActions.UI.LineSkip.performed += OnRotate;
    }

    private void OnEnable()
    {
        m_inputActions?.Enable();
    }

    private void Update()
    {
        if (!m_isRunning || m_navigationInput.sqrMagnitude < 0.25f)
            return;

        if (Time.unscaledTime < m_nextControllerMoveTime)
            return;

        Vector2Int direction = GetNavigationDirection();

        if (direction == Vector2Int.zero)
            return;

        if (m_controllerPiece != null)
            MoveControllerPiece(direction);
        else
            MovePieceSelection(direction);

        m_nextControllerMoveTime =
            Time.unscaledTime + Mathf.Max(0.05f, m_controllerMoveRepeatDelay);
    }

    private void OnDestroy()
    {
        if (m_inputActions == null)
            return;

        m_inputActions.Dispose();
        m_inputActions = null;
    }

    private void OnValidate()
    {
        m_controllerMoveRepeatDelay =
            Mathf.Max(0.05f, m_controllerMoveRepeatDelay);
    }

    /// <summary>
    /// Generates and starts a new luggage puzzle.
    /// </summary>
    /// <returns>True if the puzzle started successfully.</returns>
    public bool StartGame()
    {
        if (m_isRunning)
            return true;

        if (!isActiveAndEnabled || m_grid == null || m_spawnArea == null)
        {
            Debug.LogError("[LuggageGame] Missing UI references.");
            return false;
        }

        m_grid.ForceUpdateRectTransforms();
        m_spawnArea.ForceUpdateRectTransforms();

        Canvas gridCanvas = m_grid.GetComponentInParent<Canvas>();
        Canvas spawnCanvas = m_spawnArea.GetComponentInParent<Canvas>();

        if (gridCanvas == null || spawnCanvas == null ||
            gridCanvas.rootCanvas != spawnCanvas.rootCanvas)
        {
            Debug.LogError(
                "[LuggageGame] Grid and Spawn Area need the same Canvas.");
            return false;
        }

        m_dragLayer = gridCanvas.rootCanvas.transform as RectTransform;

        if (m_dragLayer == null)
            return false;

        LuggagePuzzleGenerator.Settings settings =
            new LuggagePuzzleGenerator.Settings
            {
                randomize = m_randomizePuzzle,
                fixedGridSize = new Vector2Int(m_gridWidth, m_gridHeight),
                minGridSize = new Vector2Int(m_minGridWidth, m_minGridHeight),
                maxGridSize = new Vector2Int(m_maxGridWidth, m_maxGridHeight),
                pieceCountRange = new Vector2Int(m_minPieceCount, m_maxPieceCount),
                blockedCellRange = new Vector2Int(m_minBlockedCells, m_maxBlockedCells),
                generationAttempts = m_generationAttempts,
                maxSearchNodes = m_maxSearchNodes
            };

        if (!LuggagePuzzleGenerator.TryGenerate(
            m_luggagePrefabs,
            settings,
            out LuggagePuzzleGenerator.PuzzleData puzzle))
            return false;

        m_gridWidth = puzzle.Width;
        m_gridHeight = puzzle.Height;
        m_blockedGrid = puzzle.BlockedCells;

        Vector2 cellSize = CellSize;

        if (cellSize.x <= 0f || cellSize.y <= 0f)
        {
            Debug.LogError("[LuggageGame] Grid has invalid dimensions.");
            return false;
        }

        m_isRunning = false;
        m_isComplete = false;
        m_controllerPiece = null;
        m_navigationInput = Vector2.zero;
        m_nextControllerMoveTime = 0f;
        m_selectedPieceIndex = -1;
        m_isControllerSelecting = false;

        ClearPieces();
        ClearGridVisuals();

        m_occupiedGrid = new LuggagePiece[m_gridWidth, m_gridHeight];

        GenerateGridVisuals(cellSize);

        if (!SpawnPieces(puzzle.Pieces, cellSize))
        {
            Debug.LogError(
                "[LuggageGame] Spawn area is too small to fit the luggage.");

            ClearPieces();
            ClearGridVisuals();
            m_occupiedGrid = null;
            return false;
        }

        UpdateControllerSelection();

        Interact.SetInteractionLock(true);
        player.freeze = true;

        m_isRunning = true;
        return true;
    }

    private void OnNavigate(CallbackContext _context)
    {
        m_navigationInput = _context.ReadValue<Vector2>();

        if (m_navigationInput.sqrMagnitude < 0.25f)
            m_nextControllerMoveTime = 0f;
    }

    private void OnSubmit(CallbackContext _context)
    {
        if (!m_isRunning || m_isComplete)
            return;

        if (m_controllerPiece == null)
        {
            BeginControllerDragSelectedPiece();
        }
        else
        {
            bool placed = PlacePieceAtGrid(
                m_controllerPiece,
                m_controllerGridPosition.x,
                m_controllerGridPosition.y,
                GetGridPosition(
                    m_controllerGridPosition.x,
                    m_controllerGridPosition.y,
                    m_controllerPiece.Size
                )
            );

            if (!placed)
                ReturnControllerPieceToOriginalPosition();
        }
    }

    private void OnRotate(CallbackContext _context)
    {
        if (!m_isRunning || m_isComplete || m_controllerPiece == null)
            return;

        m_controllerPiece.RotatePiece();
    }

    private Vector2Int GetNavigationDirection()
    {
        if (Mathf.Abs(m_navigationInput.x) > Mathf.Abs(m_navigationInput.y))
        {
            return new Vector2Int(
                m_navigationInput.x > 0f ? 1 : -1,
                0
            );
        }

        return new Vector2Int(
            0,
            m_navigationInput.y > 0f ? 1 : -1
        );
    }

    private void MovePieceSelection(Vector2Int _direction)
    {
        if (m_pieces.Count == 0)
            return;

        if (m_selectedPieceIndex < 0 ||
            m_selectedPieceIndex >= m_pieces.Count)
        {
            m_selectedPieceIndex = 0;
            m_isControllerSelecting = true;
            UpdateControllerSelection();
            return;
        }

        LuggagePiece currentPiece = m_pieces[m_selectedPieceIndex];

        if (currentPiece == null)
            return;

        Vector2 currentPosition = m_dragLayer.InverseTransformPoint(
            currentPiece.transform.position
        );

        int nextIndex = -1;
        float bestScore = float.MaxValue;

        foreach (LuggagePiece piece in m_pieces)
        {
            if (piece == null || piece == currentPiece)
                continue;

            Vector2 candidatePosition = m_dragLayer.InverseTransformPoint(
                piece.transform.position
            );

            Vector2 difference = candidatePosition - currentPosition;
            float forwardDistance = Vector2.Dot(difference, _direction);

            if (forwardDistance <= 0f)
                continue;

            float sideDistance = Mathf.Abs(
                difference.x * _direction.y -
                difference.y * _direction.x
            );

            float score = forwardDistance + sideDistance * 2f;

            if (score < bestScore)
            {
                bestScore = score;
                nextIndex = m_pieces.IndexOf(piece);
            }
        }

        if (nextIndex < 0)
            return;

        m_selectedPieceIndex = nextIndex;
        m_isControllerSelecting = true;

        UpdateControllerSelection();
    }

    private void MoveControllerPiece(Vector2Int _direction)
    {
        if (m_controllerPiece == null)
            return;

        m_controllerGridPosition += _direction;
        UpdateControllerPlacement(m_controllerPiece);
    }

    private void BeginControllerDragSelectedPiece()
    {
        if (m_selectedPieceIndex < 0 ||
            m_selectedPieceIndex >= m_pieces.Count)
            return;

        LuggagePiece piece = m_pieces[m_selectedPieceIndex];

        if (piece == null)
            return;

        bool wasPlaced = piece.IsPlaced;

        Vector2Int gridPosition = Vector2Int.zero;
        bool hasGridPosition =
            wasPlaced && TryGetPlacedGridPosition(piece, out gridPosition);

        ClearPieceOccupancy(piece);

        if (!hasGridPosition &&
            !TryFindFirstAvailablePosition(piece, out gridPosition))
        {
            gridPosition = Vector2Int.zero;
        }

        m_controllerPiece = piece;
        m_controllerGridPosition = gridPosition;

        m_controllerPieceWasPlaced = wasPlaced && hasGridPosition;
        m_controllerOriginalGridPosition = gridPosition;

        piece.BeginControllerDrag(
            m_grid,
            GetGridPosition(
                gridPosition.x,
                gridPosition.y,
                piece.Size
            ),
            CellSize
        );

        UpdateControllerSelection();
        UpdateControllerPlacement(piece);
    }

    private void ReturnControllerPieceToOriginalPosition()
    {
        if (m_controllerPiece == null)
            return;

        LuggagePiece piece = m_controllerPiece;

        ClearPlacementPreview();

        if (m_controllerPieceWasPlaced &&
            CanPlacePiece(
                piece,
                m_controllerOriginalGridPosition.x,
                m_controllerOriginalGridPosition.y
            ))
        {
            PlacePieceAtGrid(
                piece,
                m_controllerOriginalGridPosition.x,
                m_controllerOriginalGridPosition.y,
                GetGridPosition(
                    m_controllerOriginalGridPosition.x,
                    m_controllerOriginalGridPosition.y,
                    piece.Size
                )
            );
        }
        else
        {
            piece.ReturnToHome();

            m_controllerPiece = null;

            UpdateControllerSelection();
        }
    }

    /// <summary>
    /// Updates the held controller piece after it has moved or rotated.
    /// </summary>
    /// <param name="_piece">The luggage piece being controlled.</param>
    internal void UpdateControllerPlacement(LuggagePiece _piece)
    {
        if (!m_isRunning || _piece == null ||
            _piece != m_controllerPiece)
            return;

        Vector2Int size = _piece.Size;

        m_controllerGridPosition.x = Mathf.Clamp(
            m_controllerGridPosition.x,
            0,
            Mathf.Max(0, m_gridWidth - size.x)
        );

        m_controllerGridPosition.y = Mathf.Clamp(
            m_controllerGridPosition.y,
            0,
            Mathf.Max(0, m_gridHeight - size.y)
        );

        _piece.MoveControllerDrag(
            GetGridPosition(
                m_controllerGridPosition.x,
                m_controllerGridPosition.y,
                size
            )
        );

        UpdatePlacementPreviewAtGridPosition(
            _piece,
            m_controllerGridPosition.x,
            m_controllerGridPosition.y
        );
    }

    private bool TryFindFirstAvailablePosition(
        LuggagePiece _piece,
        out Vector2Int _position)
    {
        _position = Vector2Int.zero;

        Vector2Int size = _piece.Size;

        for (int y = 0; y <= m_gridHeight - size.y; y++)
        {
            for (int x = 0; x <= m_gridWidth - size.x; x++)
            {
                if (!CanPlacePiece(_piece, x, y))
                    continue;

                _position = new Vector2Int(x, y);
                return true;
            }
        }

        return false;
    }

    private bool TryGetPlacedGridPosition(
        LuggagePiece _piece,
        out Vector2Int _position)
    {
        _position = Vector2Int.zero;

        if (_piece == null || m_grid == null)
            return false;

        RectTransform pieceRect =
            _piece.GetComponent<RectTransform>();

        Vector2 cellSize = CellSize;

        if (cellSize.x <= 0f || cellSize.y <= 0f)
            return false;

        Vector2Int size = _piece.Size;

        float startX = -m_gridWidth * cellSize.x * 0.5f;
        float startY = -m_gridHeight * cellSize.y * 0.5f;

        int x = Mathf.RoundToInt(
            (pieceRect.anchoredPosition.x - startX) / cellSize.x -
            size.x * 0.5f
        );

        int y = Mathf.RoundToInt(
            (pieceRect.anchoredPosition.y - startY) / cellSize.y -
            size.y * 0.5f
        );

        if (x < 0 || y < 0 ||
            x + size.x > m_gridWidth ||
            y + size.y > m_gridHeight)
            return false;

        _position = new Vector2Int(x, y);
        return true;
    }

    private Vector2 GetGridPosition(
        int _x,
        int _y,
        Vector2Int _size)
    {
        Vector2 cellSize = CellSize;

        float startX = -m_gridWidth * cellSize.x * 0.5f;
        float startY = -m_gridHeight * cellSize.y * 0.5f;

        return new Vector2(
            startX + (_x + _size.x * 0.5f) * cellSize.x,
            startY + (_y + _size.y * 0.5f) * cellSize.y
        );
    }

    private void UpdateControllerSelection()
    {
        for (int i = 0; i < m_pieces.Count; i++)
        {
            LuggagePiece piece = m_pieces[i];

            if (piece == null)
                continue;

            bool isSelected =
                m_isControllerSelecting &&
                m_controllerPiece == null &&
                i == m_selectedPieceIndex;

            piece.SetControllerSelected(isSelected);
        }
    }

    private void GenerateGridVisuals(Vector2 _cellSize)
    {
        m_gridImages = new Image[m_gridWidth, m_gridHeight];

        float gapX = Mathf.Clamp(m_cellGap, 0f, _cellSize.x - 1f);
        float gapY = Mathf.Clamp(m_cellGap, 0f, _cellSize.y - 1f);

        float startX = -m_gridWidth * _cellSize.x * 0.5f;
        float startY = -m_gridHeight * _cellSize.y * 0.5f;

        float edgeAspect = 1f;

        if (m_edgeCellSprite != null &&
            m_edgeCellSprite.rect.height > 0f)
        {
            edgeAspect =
                m_edgeCellSprite.rect.width /
                m_edgeCellSprite.rect.height;
        }

        for (int x = -1; x <= m_gridWidth; x++)
        {
            for (int y = -1; y <= m_gridHeight; y++)
            {
                bool outsideX = x < 0 || x >= m_gridWidth;
                bool outsideY = y < 0 || y >= m_gridHeight;

                bool isBorder = outsideX || outsideY;
                bool isCorner = outsideX && outsideY;

                Sprite sprite;
                Color color;
                Quaternion rotation = Quaternion.identity;

                Vector2 size = new Vector2(
                    _cellSize.x - gapX,
                    _cellSize.y - gapY
                );

                if (isCorner)
                {
                    sprite = m_cornerCellSprite;
                    color = Color.white;
                }
                else if (isBorder)
                {
                    sprite = m_edgeCellSprite;
                    color = Color.white;

                    // Keep the edge sprite's original vertical proportions.
                    size = new Vector2(
                        (_cellSize.y - gapY) * edgeAspect,
                        _cellSize.y - gapY
                    );

                    // Rotate the vertical edge sprite for the top and bottom.
                    if (outsideY)
                    {
                        rotation = Quaternion.Euler(0f, 0f, 90f);
                    }
                }
                else if (m_blockedGrid[x, y])
                {
                    sprite = m_unplaceableCellSprite;
                    color = m_blockedCellColor;
                }
                else
                {
                    sprite = m_placeableCellSprite;
                    color = m_cellColor;
                }

                GameObject cell = new GameObject(
                    $"GridCell_{x}_{y}",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image)
                );

                cell.transform.SetParent(m_grid, false);

                RectTransform rect = cell.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);

                rect.sizeDelta = size;

                rect.anchoredPosition = new Vector2(
                    startX + (x + 0.5f) * _cellSize.x,
                    startY + (y + 0.5f) * _cellSize.y
                );

                rect.localRotation = rotation;

                Image image = cell.GetComponent<Image>();
                image.sprite = sprite;
                image.color = color;
                image.raycastTarget = false;

                if (isBorder && !isCorner)
                    image.preserveAspect = true;

                if (!isBorder)
                    m_gridImages[x, y] = image;

                cell.transform.SetAsFirstSibling();
                m_gridVisuals.Add(cell);
            }
        }
    }

    private bool SpawnPieces(
        List<LuggagePiece> _prefabs,
        Vector2 _cellSize)
    {
        if (_prefabs == null || _prefabs.Count == 0)
            return false;

        Rect area = m_spawnArea.rect;

        if (area.width <= 0f || area.height <= 0f)
            return false;

        int pieceCount = _prefabs.Count;
        float spacing = Mathf.Max(0f, m_spawnSpacing);

        float paddingX = Mathf.Min(spacing, area.width * 0.1f);
        float paddingY = Mathf.Min(spacing, area.height * 0.1f);

        float availableWidth = area.width - paddingX * 2f;
        float availableHeight = area.height - paddingY * 2f;

        if (availableWidth <= 0f || availableHeight <= 0f)
            return false;

        float aspectRatio = area.width / area.height;

        int columns = Mathf.Clamp(
            Mathf.RoundToInt(Mathf.Sqrt(pieceCount * aspectRatio)),
            1,
            pieceCount
        );

        int rows = Mathf.CeilToInt((float)pieceCount / columns);

        float spacingX = columns > 1 ? spacing : 0f;
        float spacingY = rows > 1 ? spacing : 0f;

        float[] columnWidths = new float[columns];
        float[] rowHeights = new float[rows];

        for (int i = 0; i < pieceCount; i++)
        {
            Vector2 size = new Vector2(
                _cellSize.x * _prefabs[i].Size.x,
                _cellSize.y * _prefabs[i].Size.y
            );

            int column = i % columns;
            int row = i / columns;

            columnWidths[column] = Mathf.Max(
                columnWidths[column],
                size.x
            );

            rowHeights[row] = Mathf.Max(
                rowHeights[row],
                size.y
            );
        }

        float totalWidth = spacingX * (columns - 1);
        float totalHeight = spacingY * (rows - 1);

        foreach (float width in columnWidths)
            totalWidth += width;

        foreach (float height in rowHeights)
            totalHeight += height;

        float scale = 1f;

        if (totalWidth > availableWidth)
            scale = Mathf.Min(scale, availableWidth / totalWidth);

        if (totalHeight > availableHeight)
            scale = Mathf.Min(scale, availableHeight / totalHeight);

        if (scale <= 0f)
            return false;

        float scaledWidth = totalWidth * scale;
        float scaledHeight = totalHeight * scale;

        float startX = -scaledWidth * 0.5f;
        float startY = scaledHeight * 0.5f;

        float[] columnPositions = new float[columns];
        float[] rowPositions = new float[rows];

        float currentX = startX;

        for (int x = 0; x < columns; x++)
        {
            columnPositions[x] =
                currentX + columnWidths[x] * scale * 0.5f;

            currentX += columnWidths[x] * scale + spacingX * scale;
        }

        float currentY = startY;

        for (int y = 0; y < rows; y++)
        {
            rowPositions[y] =
                currentY - rowHeights[y] * scale * 0.5f;

            currentY -= rowHeights[y] * scale + spacingY * scale;
        }

        for (int i = 0; i < pieceCount; i++)
        {
            LuggagePiece piece = Instantiate(
                _prefabs[i],
                m_spawnArea,
                false
            );

            piece.gameObject.SetActive(true);

            int column = i % columns;
            int row = i / columns;

            Vector2 spawnPosition = new Vector2(
                columnPositions[column],
                rowPositions[row]
            );

            piece.Initialize(
                this,
                _cellSize * scale,
                spawnPosition
            );

            m_pieces.Add(piece);
        }

        return true;
    }

    private void ClearPieces()
    {
        foreach (LuggagePiece piece in m_pieces)
        {
            if (piece != null)
                Destroy(piece.gameObject);
        }

        m_pieces.Clear();
    }

    private void ClearGridVisuals()
    {
        foreach (GameObject cell in m_gridVisuals)
        {
            if (cell != null)
                Destroy(cell);
        }

        m_gridVisuals.Clear();
        m_previewCells.Clear();
        m_gridImages = null;
    }

    internal bool BeginDrag(
        LuggagePiece _piece,
        PointerEventData _eventData)
    {
        if (!m_isRunning || m_isComplete ||
            _piece == null || !m_pieces.Contains(_piece))
            return false;

        ClearPlacementPreview();

        m_isControllerSelecting = false;
        UpdateControllerSelection();

        if (!_piece.BeginDrag(m_dragLayer, _eventData))
            return false;

        m_selectedPieceIndex = m_pieces.IndexOf(_piece);

        ClearPieceOccupancy(_piece);
        return true;
    }

    internal void UpdatePlacementPreview(
        LuggagePiece _piece,
        Vector2 _screenPosition,
        Camera _eventCamera,
        Vector2Int _grabbedCell)
    {
        ClearPlacementPreview();

        if (!m_isRunning || m_isComplete ||
            _piece == null || m_gridImages == null)
            return;

        if (!TryGetPlacement(
            _piece,
            _screenPosition,
            _eventCamera,
            _grabbedCell,
            out int pieceX,
            out int pieceY,
            out _))
            return;

        UpdatePlacementPreviewAtGridPosition(
            _piece,
            pieceX,
            pieceY
        );
    }

    private void UpdatePlacementPreviewAtGridPosition(
        LuggagePiece _piece,
        int _pieceX,
        int _pieceY)
    {
        ClearPlacementPreview();

        if (!m_isRunning || m_isComplete ||
            _piece == null || m_gridImages == null)
            return;

        bool canPlace = CanPlacePiece(_piece, _pieceX, _pieceY);

        foreach (Vector2Int cell in _piece.OccupiedCells)
        {
            int x = _pieceX + cell.x;
            int y = _pieceY + cell.y;

            if (x < 0 || y < 0 ||
                x >= m_gridWidth || y >= m_gridHeight)
                continue;

            m_gridImages[x, y].color = canPlace
                ? m_validPlacementColor
                : m_invalidPlacementColor;

            m_previewCells.Add(new Vector2Int(x, y));
        }
    }

    private void ClearPlacementPreview()
    {
        if (m_gridImages == null || m_blockedGrid == null)
        {
            m_previewCells.Clear();
            return;
        }

        foreach (Vector2Int cell in m_previewCells)
        {
            m_gridImages[cell.x, cell.y].color =
                m_blockedGrid[cell.x, cell.y]
                    ? m_blockedCellColor
                    : m_cellColor;
        }

        m_previewCells.Clear();
    }

    internal bool TryPlacePiece(
        LuggagePiece _piece,
        Vector2 _screenPosition,
        Camera _eventCamera,
        Vector2Int _grabbedCell)
    {
        ClearPlacementPreview();

        if (!m_isRunning || m_isComplete ||
            _piece == null || !m_pieces.Contains(_piece))
            return false;

        if (!TryGetPlacement(
            _piece,
            _screenPosition,
            _eventCamera,
            _grabbedCell,
            out int pieceX,
            out int pieceY,
            out Vector2 position))
            return false;

        return PlacePieceAtGrid(_piece, pieceX, pieceY, position);
    }

    private bool PlacePieceAtGrid(
        LuggagePiece _piece,
        int _pieceX,
        int _pieceY,
        Vector2 _position)
    {
        if (!CanPlacePiece(_piece, _pieceX, _pieceY))
            return false;

        foreach (Vector2Int cell in _piece.OccupiedCells)
        {
            int x = _pieceX + cell.x;
            int y = _pieceY + cell.y;
            m_occupiedGrid[x, y] = _piece;
        }

        _piece.PlaceInGrid(m_grid, _position, CellSize);

        if (m_controllerPiece == _piece)
            m_controllerPiece = null;

        ClearPlacementPreview();
        UpdateControllerSelection();

        CheckCompletion();
        return true;
    }

    private bool TryGetPlacement(
        LuggagePiece _piece,
        Vector2 _screenPosition,
        Camera _eventCamera,
        Vector2Int _grabbedCell,
        out int _pieceX,
        out int _pieceY,
        out Vector2 _position)
    {
        _pieceX = 0;
        _pieceY = 0;
        _position = Vector2.zero;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            m_grid,
            _screenPosition,
            _eventCamera,
            out Vector2 localPoint))
            return false;

        Vector2 cellSize = CellSize;

        if (cellSize.x <= 0f || cellSize.y <= 0f)
            return false;

        Vector2 centerOffset = new Vector2(
            (0.5f - m_grid.pivot.x) * m_grid.rect.width,
            (0.5f - m_grid.pivot.y) * m_grid.rect.height
        );

        Vector2 point = localPoint - centerOffset;

        float startX = -m_gridWidth * cellSize.x * 0.5f;
        float startY = -m_gridHeight * cellSize.y * 0.5f;

        float toleranceX = cellSize.x * Mathf.Max(0f, m_snapTolerance);
        float toleranceY = cellSize.y * Mathf.Max(0f, m_snapTolerance);

        Rect placementBounds = new Rect(
            startX - toleranceX,
            startY - toleranceY,
            m_gridWidth * cellSize.x + toleranceX * 2f,
            m_gridHeight * cellSize.y + toleranceY * 2f
        );

        if (!placementBounds.Contains(point))
            return false;

        int pointerX = Mathf.Clamp(
            Mathf.FloorToInt((point.x - startX) / cellSize.x),
            0,
            m_gridWidth - 1
        );

        int pointerY = Mathf.Clamp(
            Mathf.FloorToInt((point.y - startY) / cellSize.y),
            0,
            m_gridHeight - 1
        );

        _pieceX = pointerX - _grabbedCell.x;
        _pieceY = pointerY - _grabbedCell.y;

        Vector2Int size = _piece.Size;

        _position = GetGridPosition(_pieceX, _pieceY, size);

        return true;
    }

    private bool CanPlacePiece(
        LuggagePiece _piece,
        int _startX,
        int _startY)
    {
        Vector2Int size = _piece.Size;

        // Check the bounding box first. This keeps grid positioning consistent
        // even when some cells inside the box are empty.
        if (_startX < 0 || _startY < 0 ||
            _startX + size.x > m_gridWidth ||
            _startY + size.y > m_gridHeight)
            return false;

        foreach (Vector2Int cell in _piece.OccupiedCells)
        {
            int x = _startX + cell.x;
            int y = _startY + cell.y;

            if (m_blockedGrid[x, y] || m_occupiedGrid[x, y] != null)
                return false;
        }

        return true;
    }

    private void ClearPieceOccupancy(LuggagePiece _piece)
    {
        if (m_occupiedGrid == null)
            return;

        for (int x = 0; x < m_gridWidth; x++)
        {
            for (int y = 0; y < m_gridHeight; y++)
            {
                if (m_occupiedGrid[x, y] == _piece)
                    m_occupiedGrid[x, y] = null;
            }
        }
    }

    private void CheckCompletion()
    {
        foreach (LuggagePiece piece in m_pieces)
        {
            if (piece == null || !piece.IsPlaced)
                return;
        }

        for (int x = 0; x < m_gridWidth; x++)
        {
            for (int y = 0; y < m_gridHeight; y++)
            {
                if (!m_blockedGrid[x, y] && m_occupiedGrid[x, y] == null)
                    return;
            }
        }

        m_isComplete = true;
        m_isRunning = false;

        m_onPackingCompleted?.Invoke();
        EndGame();
    }

    private void EndGame()
    {
        Interact.SetInteractionLock(false);

        player.freeze = false;

        if (m_gameUI != null)
            m_gameUI.SetActive(false);

        QuestController.Instance.CompleteMicrogame(m_gameID);

        foreach (MicroGameStart gameStart in
            FindObjectsByType<MicroGameStart>(FindObjectsSortMode.None))
        {
            if (gameStart.gameID == m_gameID)
            {
                gameStart.ResetInteraction();
                break;
            }
        }
    }

    /// <summary>
    /// Returns all luggage pieces to their spawn positions and resets the puzzle.
    /// </summary>
    public void ResetGame()
    {
        ClearPlacementPreview();
        ClearGridOccupancy();

        m_controllerPiece = null;
        m_navigationInput = Vector2.zero;
        m_nextControllerMoveTime = 0f;

        foreach (LuggagePiece piece in m_pieces)
        {
            if (piece != null)
                piece.ReturnToHome();
        }

        m_isComplete = false;
        m_isRunning = isActiveAndEnabled && m_pieces.Count > 0;

        m_selectedPieceIndex = -1;
        m_isControllerSelecting = false;
        UpdateControllerSelection();
    }

    private void ClearGridOccupancy()
    {
        if (m_occupiedGrid == null)
            return;

        for (int x = 0; x < m_gridWidth; x++)
        {
            for (int y = 0; y < m_gridHeight; y++)
                m_occupiedGrid[x, y] = null;
        }
    }

    private void OnDisable()
    {
        m_inputActions?.Disable();

        m_navigationInput = Vector2.zero;
        m_controllerPiece = null;

        bool wasRunning = m_isRunning;
        m_isRunning = false;

        ClearPlacementPreview();

        if (wasRunning)
        {
            Interact.SetInteractionLock(false);
            player.freeze = false;
        }

        // Keep the completed state after the UI is closed on a win.
        if (m_isComplete)
            return;

        ClearGridOccupancy();

        foreach (LuggagePiece piece in m_pieces)
        {
            if (piece != null)
                piece.ReturnToHome();
        }
    }
}