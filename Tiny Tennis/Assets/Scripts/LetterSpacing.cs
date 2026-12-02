using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Дополнительное расстояние между буквами для uGUI Text
/// (встроенного letter spacing в нём нет).
///
/// Сдвигаем каждый символ на его индекс × spacing, а при keepCentered
/// компенсируем половинную ширину, чтобы текст остался по центру.
/// </summary>
[RequireComponent(typeof(Text))]
public class LetterSpacing : BaseMeshEffect
{
    [Tooltip("Дополнительное расстояние между буквами, пиксели")]
    [SerializeField] private float spacing = 6f;

    [Tooltip("Компенсировать сдвиг, чтобы текст оставался по центру")]
    [SerializeField] private bool keepCentered = true;

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        if (Mathf.Approximately(spacing, 0f)) return;

        var text = GetComponent<Text>();
        int charCount = text != null && !string.IsNullOrEmpty(text.text) ? text.text.Length : 0;

        var verts = new List<UIVertex>(vh.currentVertCount);
        vh.GetUIVertexStream(verts);

        // uGUI генерирует по 6 вершин (два треугольника) на символ
        const int vertsPerChar = 6;
        float centerShift = keepCentered && charCount > 0 ? (charCount - 1) * 0.5f * spacing : 0f;

        for (int i = 0; i < verts.Count; i++)
        {
            int charIndex = i / vertsPerChar;
            UIVertex vertex = verts[i];
            vertex.position.x += charIndex * spacing - centerShift;
            verts[i] = vertex;
        }

        vh.Clear();
        vh.AddUIVertexTriangleStream(verts);
    }
}
