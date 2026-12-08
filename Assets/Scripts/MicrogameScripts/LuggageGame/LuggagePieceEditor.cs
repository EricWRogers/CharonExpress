#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Custom inspector for configuring the occupied shape of a LuggagePiece.
/// </summary>
[CanEditMultipleObjects]
[CustomEditor(typeof(LuggagePiece))]
public class LuggagePieceEditor : Editor
{
    private SerializedProperty m_sizeProperty;
    private SerializedProperty m_shapeCellsProperty;

    private void OnEnable()
    {
        m_sizeProperty = serializedObject.FindProperty("m_size");
        m_shapeCellsProperty = serializedObject.FindProperty("m_shapeCells");
    }

    /// <summary>
    /// Draws the custom inspector for the LuggagePiece component.
    /// </summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawPropertiesExcluding(
            serializedObject,
            "m_size",
            "m_shapeCells"
        );

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Luggage Shape", EditorStyles.boldLabel);

        if (m_sizeProperty == null || m_shapeCellsProperty == null)
        {
            EditorGUILayout.HelpBox(
                "Could not find m_size or m_shapeCells. Check the field names in LuggagePiece.",
                MessageType.Error
            );

            serializedObject.ApplyModifiedProperties();
            return;
        }

        EditorGUILayout.PropertyField(
            m_sizeProperty,
            new GUIContent(
                "Size",
                "Defines the width and height of the luggage shape grid."
            )
        );

        Vector2Int size = m_sizeProperty.vector2IntValue;

        int width = Mathf.Max(1, size.x);
        int height = Mathf.Max(1, size.y);

        EditorGUILayout.HelpBox(
            "Click the cells to define the occupied shape. " +
            "An empty shape uses a full rectangle.",
            MessageType.Info
        );

        HashSet<Vector2Int> occupiedCells = new HashSet<Vector2Int>();

        if (m_shapeCellsProperty.arraySize == 0)
        {
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    occupiedCells.Add(new Vector2Int(x, y));
                }
            }
        }
        else
        {
            for (int i = 0; i < m_shapeCellsProperty.arraySize; i++)
            {
                Vector2Int cell = m_shapeCellsProperty
                    .GetArrayElementAtIndex(i)
                    .vector2IntValue;

                occupiedCells.Add(cell);
            }
        }

        List<Vector2Int> updatedCells = new List<Vector2Int>();
        bool gridChanged = false;

        for (int y = height - 1; y >= 0; y--)
        {
            EditorGUILayout.BeginHorizontal();

            for (int x = 0; x < width; x++)
            {
                Vector2Int cell = new Vector2Int(x, y);

                bool wasOccupied = occupiedCells.Contains(cell);

                bool isOccupied = GUILayout.Toggle(
                    wasOccupied,
                    GUIContent.none,
                    "Button",
                    GUILayout.Width(30),
                    GUILayout.Height(30)
                );

                if (isOccupied)
                {
                    updatedCells.Add(cell);
                }

                if (isOccupied != wasOccupied)
                {
                    gridChanged = true;
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        if (gridChanged)
        {
            m_shapeCellsProperty.arraySize = updatedCells.Count;

            for (int i = 0; i < updatedCells.Count; i++)
            {
                m_shapeCellsProperty
                    .GetArrayElementAtIndex(i)
                    .vector2IntValue = updatedCells[i];
            }
        }

        EditorGUILayout.Space();

        if (m_shapeCellsProperty.arraySize > 0)
        {
            if (GUILayout.Button("Use Full Rectangle"))
            {
                m_shapeCellsProperty.ClearArray();
            }
        }

        serializedObject.ApplyModifiedProperties();
    }
}
#endif