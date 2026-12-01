using System.Collections.Generic;
using UnityEngine;

public static class LuggagePuzzleGenerator
{
    private const float m_rotationPuzzleChance = 0.4f;

    public struct Settings
    {
        public bool randomize;
        public Vector2Int fixedGridSize;
        public Vector2Int minGridSize;
        public Vector2Int maxGridSize;
        public Vector2Int pieceCountRange;
        public Vector2Int blockedCellRange;
        public int generationAttempts;
        public int maxSearchNodes;
    }

    public sealed class PuzzleData
    {
        public int Width { get; }
        public int Height { get; }
        public List<LuggagePiece> Pieces { get; }
        public bool[,] BlockedCells { get; }

        /// <summary>
        /// Creates the generated puzzle data.
        /// </summary>
        /// <param name="_width">The width of the puzzle grid.</param>
        /// <param name="_height">The height of the puzzle grid.</param>
        /// <param name="_pieces">The luggage pieces used by the puzzle.</param>
        /// <param name="_blockedCells">The blocked grid cells.</param>
        public PuzzleData(
            int _width,
            int _height,
            List<LuggagePiece> _pieces,
            bool[,] _blockedCells)
        {
            Width = _width;
            Height = _height;
            Pieces = _pieces;
            BlockedCells = _blockedCells;
        }
    }

    /// <summary>
    /// Generates a puzzle using the supplied luggage prefabs and settings.
    /// </summary>
    /// <param name="_prefabs">The available luggage piece prefabs.</param>
    /// <param name="_settings">The puzzle generation settings.</param>
    /// <param name="_puzzle">The generated puzzle data.</param>
    /// <returns>True if a valid puzzle was generated.</returns>
    public static bool TryGenerate(
        List<LuggagePiece> _prefabs,
        Settings _settings,
        out PuzzleData _puzzle)
    {
        _puzzle = null;

        if (_prefabs == null || _prefabs.Count == 0)
            return false;

        List<LuggagePiece> available = new List<LuggagePiece>();

        foreach (LuggagePiece prefab in _prefabs)
        {
            if (prefab == null ||
                prefab.Size.x < 1 ||
                prefab.Size.y < 1 ||
                prefab.GetOccupiedCellCount() < 1)
            {
                Debug.LogError(
                    "[LuggagePuzzleGenerator] Invalid luggage prefab.");
                return false;
            }

            if (!available.Contains(prefab))
                available.Add(prefab);
        }

        LuggagePiece rotatablePiece = FindRotatablePiece(available);

        int attempts = _settings.randomize
            ? Mathf.Max(1, _settings.generationAttempts)
            : 1;

        bool rotationPuzzleRequested =
            Random.value < m_rotationPuzzleChance &&
            rotatablePiece != null;

        int totalAttempts = rotationPuzzleRequested
            ? attempts * 2
            : attempts;

        for (int attempt = 0; attempt < totalAttempts; attempt++)
        {
            bool requireRotation =
                rotationPuzzleRequested && attempt < attempts;

            int width = _settings.randomize
                ? RandomRange(_settings.minGridSize.x, _settings.maxGridSize.x)
                : _settings.fixedGridSize.x;

            int height = _settings.randomize
                ? RandomRange(_settings.minGridSize.y, _settings.maxGridSize.y)
                : _settings.fixedGridSize.y;

            if (width < 1 || height < 1)
                continue;

            List<LuggagePiece> pieces = new List<LuggagePiece>(available);
            Shuffle(pieces);

            if (_settings.randomize)
            {
                int min = Mathf.Clamp(
                    Mathf.Min(
                        _settings.pieceCountRange.x,
                        _settings.pieceCountRange.y),
                    1,
                    pieces.Count);

                int max = Mathf.Clamp(
                    Mathf.Max(
                        _settings.pieceCountRange.x,
                        _settings.pieceCountRange.y),
                    min,
                    pieces.Count);

                int count = Random.Range(min, max + 1);
                pieces.RemoveRange(count, pieces.Count - count);
            }

            // Ensure rotation puzzles contain a rotatable piece.
            if (requireRotation && FindRotatablePiece(pieces) == null)
            {
                if (pieces.Count == 0)
                    continue;

                int replacementIndex = Random.Range(0, pieces.Count);
                pieces[replacementIndex] = rotatablePiece;
            }

            pieces.Sort((a, b) =>
                GetArea(b).CompareTo(GetArea(a)));

            int blockedCount = width * height - GetArea(pieces);

            int minBlocked = Mathf.Max(
                0,
                Mathf.Min(
                    _settings.blockedCellRange.x,
                    _settings.blockedCellRange.y));

            int maxBlocked = Mathf.Max(
                minBlocked,
                Mathf.Max(
                    _settings.blockedCellRange.x,
                    _settings.blockedCellRange.y));

            if (blockedCount < minBlocked || blockedCount > maxBlocked)
                continue;

            int[,] layout = new int[width, height];
            int nodes = 0;
            bool searchLimitReached = false;

            bool packed = TryPack(
                pieces,
                layout,
                0,
                Mathf.Max(1, _settings.maxSearchNodes),
                ref nodes,
                ref searchLimitReached,
                requireRotation,
                false
            );

            if (!packed || searchLimitReached)
                continue;

            if (requireRotation)
            {
                bool canPackWithoutRotation = CanPackWithoutRotation(
                    pieces,
                    layout,
                    Mathf.Max(1, _settings.maxSearchNodes),
                    out bool validationLimitReached
                );

                if (canPackWithoutRotation || validationLimitReached)
                    continue;
            }

            bool[,] blocked = new bool[width, height];

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                    blocked[x, y] = layout[x, y] == 0;
            }

            _puzzle = new PuzzleData(width, height, pieces, blocked);
            return true;
        }

        Debug.LogError(
            "[LuggagePuzzleGenerator] Could not generate a valid puzzle.");

        return false;
    }

    private static LuggagePiece FindRotatablePiece(
        List<LuggagePiece> _pieces)
    {
        foreach (LuggagePiece piece in _pieces)
        {
            if (piece.CanRotate)
                return piece;
        }

        return null;
    }

    private static int RandomRange(int _a, int _b)
    {
        int min = Mathf.Max(1, Mathf.Min(_a, _b));
        int max = Mathf.Max(min, Mathf.Max(_a, _b));

        return Random.Range(min, max + 1);
    }

    private static int GetArea(List<LuggagePiece> _pieces)
    {
        int area = 0;

        foreach (LuggagePiece piece in _pieces)
            area += piece.GetOccupiedCellCount();

        return area;
    }

    private static int GetArea(LuggagePiece _piece)
    {
        return _piece.GetOccupiedCellCount();
    }

    private static bool TryPack(
        List<LuggagePiece> _pieces,
        int[,] _grid,
        int _index,
        int _maxNodes,
        ref int _nodes,
        ref bool _searchLimitReached,
        bool _requireRotation,
        bool _hasRotated)
    {
        if (_index == _pieces.Count)
            return !_requireRotation || _hasRotated;

        if (_searchLimitReached)
            return false;

        LuggagePiece piece = _pieces[_index];
        int rotationCount = piece.CanRotate ? 4 : 1;
        List<Vector2Int> cells = new List<Vector2Int>();

        // Try every quarter-turn because an L-shaped piece can have four
        // distinct orientations even when its bounding box is square.
        for (int rotation = 0; rotation < rotationCount; rotation++)
        {
            piece.GetOccupiedCells(rotation, cells);

            if (cells.Count == 0)
                continue;

            Vector2Int size = piece.GetSize(rotation);

            if (TryPackOrientation(
                _pieces,
                _grid,
                _index,
                size,
                cells,
                rotation != 0,
                _maxNodes,
                ref _nodes,
                ref _searchLimitReached,
                _requireRotation,
                _hasRotated))
                return true;

            if (_searchLimitReached)
                return false;
        }

        return false;
    }

    private static bool TryPackOrientation(
        List<LuggagePiece> _pieces,
        int[,] _grid,
        int _index,
        Vector2Int _size,
        List<Vector2Int> _cells,
        bool _rotated,
        int _maxNodes,
        ref int _nodes,
        ref bool _searchLimitReached,
        bool _requireRotation,
        bool _hasRotated)
    {
        int width = _grid.GetLength(0);
        int height = _grid.GetLength(1);

        if (_size.x > width || _size.y > height)
            return false;

        List<Vector2Int> positions = new List<Vector2Int>();

        for (int x = 0; x <= width - _size.x; x++)
        {
            for (int y = 0; y <= height - _size.y; y++)
                positions.Add(new Vector2Int(x, y));
        }

        Shuffle(positions);

        foreach (Vector2Int position in positions)
        {
            if (_nodes >= _maxNodes)
            {
                _searchLimitReached = true;
                return false;
            }

            _nodes++;

            if (!CanFit(_grid, position, _cells))
                continue;

            SetCells(_grid, position, _cells, _index + 1);

            if (TryPack(
                _pieces,
                _grid,
                _index + 1,
                _maxNodes,
                ref _nodes,
                ref _searchLimitReached,
                _requireRotation,
                _hasRotated || _rotated))
                return true;

            SetCells(_grid, position, _cells, 0);

            if (_searchLimitReached)
                return false;
        }

        return false;
    }

    private static bool CanPackWithoutRotation(
        List<LuggagePiece> _pieces,
        int[,] _solution,
        int _maxNodes,
        out bool _searchLimitReached)
    {
        int width = _solution.GetLength(0);
        int height = _solution.GetLength(1);

        int[,] restrictedGrid = new int[width, height];

        // Block cells that were unused in the generated solution.
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                if (_solution[x, y] == 0)
                    restrictedGrid[x, y] = -1;
            }
        }

        int nodes = 0;
        _searchLimitReached = false;

        return TryPack(
            _pieces,
            restrictedGrid,
            0,
            _maxNodes,
            ref nodes,
            ref _searchLimitReached,
            false,
            false
        );
    }

    private static bool CanFit(
        int[,] _grid,
        Vector2Int _position,
        List<Vector2Int> _cells)
    {
        foreach (Vector2Int cell in _cells)
        {
            int x = _position.x + cell.x;
            int y = _position.y + cell.y;

            if (x < 0 || y < 0 ||
                x >= _grid.GetLength(0) ||
                y >= _grid.GetLength(1) ||
                _grid[x, y] != 0)
                return false;
        }

        return true;
    }

    private static void SetCells(
        int[,] _grid,
        Vector2Int _position,
        List<Vector2Int> _cells,
        int _value)
    {
        foreach (Vector2Int cell in _cells)
        {
            int x = _position.x + cell.x;
            int y = _position.y + cell.y;
            _grid[x, y] = _value;
        }
    }

    private static void Shuffle<T>(List<T> _list)
    {
        for (int i = _list.Count - 1; i > 0; i--)
        {
            int index = Random.Range(0, i + 1);
            (_list[i], _list[index]) = (_list[index], _list[i]);
        }
    }
}
