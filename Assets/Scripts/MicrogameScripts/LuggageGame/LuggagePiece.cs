using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform), typeof(Image))]
public sealed class LuggagePiece : MonoBehaviour,
    IBeginDragHandler,
    IDragHandler,
    IEndDragHandler,
    IPointerEnterHandler,
    IPointerExitHandler
{
    [Header("Luggage Settings")]
    [SerializeField] private Vector2Int m_size = Vector2Int.one;
    [Tooltip("Occupied cells relative to the bottom-left of the piece. Leave empty to use a filled rectangle.")]
    [SerializeField] private List<Vector2Int> m_shapeCells =
        new List<Vector2Int>();
    [SerializeField] private bool m_canRotate = true;

    [Header("Hover and Tween Settings")]
    [SerializeField] private Color m_hoverColor =
        new Color(1f, 1f, 1f, 1f);
    [SerializeField] private Color m_dragColor =
        new Color(0.85f, 0.95f, 1f, 1f);
    [SerializeField] private float m_hoverScale = 1.05f;
    [SerializeField] private float m_dragScale = 1.08f;
    [SerializeField] private float m_tweenDuration = 0.12f;

    [Header("Rotation Settings")]
    [Tooltip("Keys that can be pressed to rotate the luggage piece.")]
    [SerializeField] private List<KeyCode> m_rotationKeys =
        new List<KeyCode> { KeyCode.Mouse1, KeyCode.R };

    private readonly List<Vector2Int> m_occupiedCells =
        new List<Vector2Int>();

    private RectTransform m_rectTransform;
    private Image m_image;
    private LuggageGame m_game;

    private Transform m_homeParent;
    private int m_homeSiblingIndex;
    private Vector2 m_homeSizeDelta;
    private Vector3 m_homePosition;
    private Color m_homeColor;

    private RectTransform m_dragLayer;
    private Vector2 m_pointerOffset;
    private Vector2 m_grabbedLocalPoint;
    private Vector2Int m_grabbedCell;

    private Coroutine m_tweenCoroutine;

    private int m_rotationSteps;
    private bool m_isDragging;
    private bool m_isControllerDragging;
    private bool m_isPlaced;
    private bool m_isHovered;
    private bool m_isControllerSelected;

    /// <summary>
    /// Gets the current bounding-box dimensions, accounting for rotation.
    /// </summary>
    public Vector2Int Size => GetSize(m_rotationSteps);

    /// <summary>
    /// Gets the cells occupied by this piece in its current orientation.
    /// </summary>
    public IReadOnlyList<Vector2Int> OccupiedCells => m_occupiedCells;

    /// <summary>
    /// Gets whether this luggage piece can be rotated.
    /// </summary>
    public bool CanRotate => m_canRotate;

    /// <summary>
    /// Gets whether this luggage piece is currently placed in the grid.
    /// </summary>
    public bool IsPlaced => m_isPlaced;

    private void Awake()
    {
        m_rectTransform = GetComponent<RectTransform>();
        m_image = GetComponent<Image>();
    }

    private void Update()
    {
        if (!m_isDragging || !m_canRotate)
            return;

        foreach (KeyCode key in m_rotationKeys)
        {
            if (Input.GetKeyDown(key))
            {
                RotatePiece();
                break;
            }
        }
    }

    private void OnValidate()
    {
        m_size.x = Mathf.Max(1, m_size.x);
        m_size.y = Mathf.Max(1, m_size.y);
        m_hoverScale = Mathf.Max(0.9f, m_hoverScale);
        m_dragScale = Mathf.Max(0.9f, m_dragScale);
        m_tweenDuration = Mathf.Max(0f, m_tweenDuration);
    }

    /// <summary>
    /// Initializes the luggage piece and saves its spawn position.
    /// </summary>
    /// <param name="_game">The luggage game managing this piece.</param>
    /// <param name="_cellSize">The dimensions of one grid cell.</param>
    /// <param name="_spawnPosition">The initial position inside the spawn area.</param>
    internal void Initialize(
        LuggageGame _game,
        Vector2 _cellSize,
        Vector2 _spawnPosition)
    {
        m_game = _game;

        m_rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        m_rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        m_rectTransform.pivot = new Vector2(0.5f, 0.5f);
        m_rectTransform.localScale = Vector3.one;
        m_rectTransform.localRotation = Quaternion.identity;

        m_rectTransform.sizeDelta = new Vector2(
            _cellSize.x * m_size.x,
            _cellSize.y * m_size.y
        );

        m_rectTransform.anchoredPosition = _spawnPosition;

        m_homeParent = transform.parent;
        m_homeSiblingIndex = transform.GetSiblingIndex();
        m_homeSizeDelta = m_rectTransform.sizeDelta;
        m_homePosition = m_rectTransform.anchoredPosition3D;
        m_homeColor = m_image.color;

        m_rotationSteps = 0;
        UpdateOccupiedCells();

        m_isDragging = false;
        m_isControllerDragging = false;
        m_isPlaced = false;
        m_isHovered = false;
        m_isControllerSelected = false;
    }

    /// <summary>
    /// Gets the dimensions of the unrotated bounding box after a rotation.
    /// </summary>
    internal Vector2Int GetSize(int _rotation)
    {
        int rotation = ((_rotation % 4) + 4) % 4;

        return rotation % 2 == 0
            ? m_size
            : new Vector2Int(m_size.y, m_size.x);
    }

    /// <summary>
    /// Copies this piece's occupied cells in the requested orientation.
    /// Used by the puzzle generator as well as the live piece.
    /// </summary>
    internal void GetOccupiedCells(
        int _rotation,
        List<Vector2Int> _results)
    {
        _results.Clear();

        if (m_shapeCells == null || m_shapeCells.Count == 0)
        {
            for (int x = 0; x < m_size.x; x++)
            {
                for (int y = 0; y < m_size.y; y++)
                    _results.Add(new Vector2Int(x, y));
            }
        }
        else
        {
            _results.AddRange(m_shapeCells);
        }

        int width = m_size.x;
        int height = m_size.y;
        int rotation = ((_rotation % 4) + 4) % 4;

        for (int step = 0; step < rotation; step++)
        {
            for (int i = 0; i < _results.Count; i++)
            {
                Vector2Int cell = _results[i];

                _results[i] = new Vector2Int(
                    height - 1 - cell.y,
                    cell.x
                );
            }

            (width, height) = (height, width);
        }    }

    private void UpdateOccupiedCells()
    {
        GetOccupiedCells(m_rotationSteps, m_occupiedCells);
    }

    /// <summary>
    /// Gets the number of occupied cells before rotation.
    /// </summary>
    internal int GetOccupiedCellCount()
    {
        return m_shapeCells == null || m_shapeCells.Count == 0
            ? m_size.x * m_size.y
            : m_shapeCells.Count;
    }

    /// <summary>
    /// Handles the pointer entering the luggage piece.
    /// </summary>
    /// <param name="_eventData">The pointer event data.</param>
    public void OnPointerEnter(PointerEventData _eventData)
    {
        m_isHovered = true;
        UpdateIdleVisuals();
    }

    /// <summary>
    /// Handles the pointer leaving the luggage piece.
    /// </summary>
    /// <param name="_eventData">The pointer event data.</param>
    public void OnPointerExit(PointerEventData _eventData)
    {
        m_isHovered = false;
        UpdateIdleVisuals();
    }

    /// <summary>
    /// Handles the start of dragging.
    /// </summary>
    /// <param name="_eventData">The pointer event data.</param>
    public void OnBeginDrag(PointerEventData _eventData)
    {
        if (m_game == null || m_isDragging)
            return;

        m_isDragging = m_game.BeginDrag(this, _eventData);
    }

    /// <summary>
    /// Handles the luggage piece while it is being dragged.
    /// </summary>
    /// <param name="_eventData">The pointer event data.</param>
    public void OnDrag(PointerEventData _eventData)
    {
        if (!m_isDragging || m_dragLayer == null)
            return;

        m_game.UpdatePlacementPreview(
            this,
            _eventData.position,
            _eventData.pressEventCamera,
            m_grabbedCell
        );

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            m_dragLayer,
            _eventData.position,
            _eventData.pressEventCamera,
            out Vector2 localPointer))
        {
            transform.position = m_dragLayer.TransformPoint(
                localPointer + m_pointerOffset
            );
        }
    }

    /// <summary>
    /// Handles the end of dragging and attempts to place the piece.
    /// </summary>
    /// <param name="_eventData">The pointer event data.</param>
    public void OnEndDrag(PointerEventData _eventData)
    {
        if (!m_isDragging)
            return;

        m_isDragging = false;

        bool placed = m_game != null && m_game.TryPlacePiece(
            this,
            _eventData.position,
            _eventData.pressEventCamera,
            m_grabbedCell
        );

        if (!placed)
            ReturnToHome();
    }

    /// <summary>
    /// Rotates the piece by 90 degrees while it is being dragged.
    /// </summary>
    public void RotatePiece()
    {
        if (!m_canRotate || !m_isDragging)
            return;

        m_rotationSteps = (m_rotationSteps + 1) % 4;
        UpdateOccupiedCells();

        m_rectTransform.localRotation = Quaternion.Euler(
            0f,
            0f,
            m_rotationSteps * 90f
        );

        if (m_isControllerDragging)
        {
            m_game?.UpdateControllerPlacement(this);
            return;
        }

        m_pointerOffset = new Vector2(
            -m_pointerOffset.y,
            m_pointerOffset.x
        );

        m_grabbedCell = GetGrabbedCell();
    }

    private Vector2Int GetGrabbedCell()
    {
        float x = m_grabbedLocalPoint.x;
        float y = m_grabbedLocalPoint.y;

        switch (m_rotationSteps)
        {
            case 1:
                (x, y) = (1f - y, x);
                break;

            case 2:
                (x, y) = (1f - x, 1f - y);
                break;

            case 3:
                (x, y) = (y, 1f - x);
                break;
        }

        Vector2Int size = Size;

        return new Vector2Int(
            Mathf.Clamp(Mathf.FloorToInt(x * size.x), 0, size.x - 1),
            Mathf.Clamp(Mathf.FloorToInt(y * size.y), 0, size.y - 1)
        );
    }

    /// <summary>
    /// Begins dragging the piece and moves it to the drag layer.
    /// </summary>
    /// <param name="_dragLayer">The Canvas transform used for dragging.</param>
    /// <param name="_eventData">The pointer event data.</param>
    /// <returns>True if the drag started successfully.</returns>
    internal bool BeginDrag(
        RectTransform _dragLayer,
        PointerEventData _eventData)
    {
        if (_dragLayer == null)
            return false;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            m_rectTransform,
            _eventData.position,
            _eventData.pressEventCamera,
            out Vector2 localPointer))
            return false;

        Rect bounds = m_rectTransform.rect;

        float normalizedX = Mathf.Clamp01(
            (localPointer.x - bounds.xMin) / bounds.width
        );

        float normalizedY = Mathf.Clamp01(
            (localPointer.y - bounds.yMin) / bounds.height
        );

        m_grabbedLocalPoint = new Vector2(normalizedX, normalizedY);
        m_grabbedCell = GetGrabbedCell();

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _dragLayer,
            _eventData.position,
            _eventData.pressEventCamera,
            out Vector2 pointerLocal))
            return false;

        Vector3 pieceLocal = _dragLayer.InverseTransformPoint(
            m_rectTransform.position
        );

        m_pointerOffset = new Vector2(
            pieceLocal.x - pointerLocal.x,
            pieceLocal.y - pointerLocal.y
        );

        m_dragLayer = _dragLayer;
        m_isControllerDragging = false;
        m_isPlaced = false;

        transform.SetParent(m_dragLayer, true);
        transform.SetAsLastSibling();

        Animate(Vector3.one * m_dragScale, m_dragColor);

        return true;
    }

    /// <summary>
    /// Begins dragging the piece using controller input.
    /// </summary>
    /// <param name="_grid">The grid the piece will move around.</param>
    /// <param name="_position">The initial position inside the grid.</param>
    /// <param name="_cellSize">The dimensions of one grid cell.</param>
    internal void BeginControllerDrag(
        RectTransform _grid,
        Vector2 _position,
        Vector2 _cellSize)
    {
        if (_grid == null)
            return;

        m_isDragging = true;
        m_isControllerDragging = true;
        m_isPlaced = false;
        m_dragLayer = null;

        transform.SetParent(_grid, false);
        transform.SetAsLastSibling();

        m_rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        m_rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        m_rectTransform.pivot = new Vector2(0.5f, 0.5f);

        m_rectTransform.sizeDelta = new Vector2(
            _cellSize.x * m_size.x,
            _cellSize.y * m_size.y
        );

        m_rectTransform.localRotation = Quaternion.Euler(
            0f,
            0f,
            m_rotationSteps * 90f
        );

        m_rectTransform.anchoredPosition = _position;

        Animate(Vector3.one * m_dragScale, m_dragColor);
    }

    /// <summary>
    /// Moves the piece to a new controller-selected grid position.
    /// </summary>
    /// <param name="_position">The new position inside the grid.</param>
    internal void MoveControllerDrag(Vector2 _position)
    {
        if (!m_isControllerDragging)
            return;

        m_rectTransform.anchoredPosition = _position;
    }

    /// <summary>
    /// Sets whether this piece is currently highlighted by controller selection.
    /// </summary>
    /// <param name="_selected">Whether the piece is selected.</param>
    internal void SetControllerSelected(bool _selected)
    {
        m_isControllerSelected = _selected;
        UpdateIdleVisuals();
    }

    private void UpdateIdleVisuals()
    {
        if (m_isDragging)
            return;

        bool highlighted = m_isHovered || m_isControllerSelected;

        Animate(
            Vector3.one * (highlighted ? m_hoverScale : 1f),
            highlighted ? m_hoverColor : m_homeColor
        );
    }

    /// <summary>
    /// Places the luggage piece inside the grid at the specified position.
    /// </summary>
    /// <param name="_grid">The grid transform.</param>
    /// <param name="_position">The position where the piece should be placed.</param>
    /// <param name="_cellSize">The dimensions of one grid cell.</param>
    internal void PlaceInGrid(
        RectTransform _grid,
        Vector2 _position,
        Vector2 _cellSize)
    {
        transform.SetParent(_grid, false);

        m_rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        m_rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        m_rectTransform.pivot = new Vector2(0.5f, 0.5f);

        m_rectTransform.sizeDelta = new Vector2(
            _cellSize.x * m_size.x,
            _cellSize.y * m_size.y
        );

        m_rectTransform.localRotation = Quaternion.Euler(
            0f,
            0f,
            m_rotationSteps * 90f
        );

        m_rectTransform.localScale = Vector3.one * m_dragScale;
        m_rectTransform.anchoredPosition = _position;

        m_dragLayer = null;
        m_isDragging = false;
        m_isControllerDragging = false;
        m_isPlaced = true;

        UpdateIdleVisuals();
    }

    /// <summary>
    /// Returns the piece to its original spawn position and orientation.
    /// </summary>
    internal void ReturnToHome()
    {
        m_isDragging = false;
        m_isControllerDragging = false;
        m_isPlaced = false;
        m_dragLayer = null;
        m_rotationSteps = 0;
        UpdateOccupiedCells();

        if (m_homeParent == null)
            return;

        transform.SetParent(m_homeParent, false);

        m_rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        m_rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        m_rectTransform.pivot = new Vector2(0.5f, 0.5f);
        m_rectTransform.sizeDelta = m_homeSizeDelta;
        m_rectTransform.anchoredPosition3D = m_homePosition;
        m_rectTransform.localRotation = Quaternion.identity;

        transform.SetSiblingIndex(Mathf.Clamp(
            m_homeSiblingIndex,
            0,
            Mathf.Max(0, m_homeParent.childCount - 1)
        ));

        UpdateIdleVisuals();
    }

    private void Animate(Vector3 _targetScale, Color _targetColor)
    {
        if (m_rectTransform == null || m_image == null)
            return;

        if (!isActiveAndEnabled || m_tweenDuration <= 0f)
        {
            m_rectTransform.localScale = _targetScale;
            m_image.color = _targetColor;
            return;
        }

        if (m_tweenCoroutine != null)
        {
            StopCoroutine(m_tweenCoroutine);
            m_tweenCoroutine = null;
        }

        m_tweenCoroutine = StartCoroutine(
            TweenVisuals(_targetScale, _targetColor)
        );
    }

    private IEnumerator TweenVisuals(
        Vector3 _targetScale,
        Color _targetColor)
    {
        Vector3 startScale = m_rectTransform.localScale;
        Color startColor = m_image.color;

        float elapsed = 0f;

        while (elapsed < m_tweenDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(elapsed / m_tweenDuration);
            progress = Mathf.SmoothStep(0f, 1f, progress);

            m_rectTransform.localScale = Vector3.Lerp(
                startScale,
                _targetScale,
                progress
            );

            m_image.color = Color.Lerp(
                startColor,
                _targetColor,
                progress
            );

            yield return null;
        }

        m_rectTransform.localScale = _targetScale;
        m_image.color = _targetColor;

        m_tweenCoroutine = null;
    }

    private void OnDisable()
    {
        if (m_tweenCoroutine == null)
            return;

        StopCoroutine(m_tweenCoroutine);
        m_tweenCoroutine = null;
    }
}
