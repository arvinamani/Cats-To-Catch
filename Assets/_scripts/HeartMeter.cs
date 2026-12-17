using UnityEngine;
using UnityEngine.UI;

namespace LostCatsPrototype
{
    // Draw both halves separately so a half-full heart keeps its outline.
    public sealed class HeartMeter : MaskableGraphic
    {
        static readonly string[] Shape = {
            "..###..###..",
            ".#+++##+++#.",
            "#++++++++++#",
            "#++++++++++#",
            "#++++++++++#",
            ".#++++++++#.",
            "..#++++++#..",
            "...#++++#...",
            "....#++#....",
            ".....##....."
        };

        int count = 5, filled = 10;

        public void Show(int hearts, int halfHearts)
        {
            count = hearts;
            filled = halfHearts;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            float unit = Mathf.Min(rect.width / (count * 14 - 2), rect.height / 10);
            float top = rect.center.y + unit * 5;
            for (int i = 0; i < count; i++)
            for (int row = 0; row < Shape.Length; row++)
            for (int col = 0; col < 12; col++)
            {
                char pixel = Shape[row][col];
                if (pixel == '.') continue;
                bool full = i * 2 + (col < 6 ? 0 : 1) < filled;
                Color32 tint = new Color32(38, 26, 45, 255);
                if (pixel == '+')
                {
                    if (!full) tint = new Color32(87, 91, 111, 255);
                    else if (row == 2 && (col == 2 || col == 3)) tint = new Color32(255, 211, 209, 255);
                    else tint = row > 5 ? color * new Color(.83f,.55f,.62f) : color;
                }
                float x = rect.xMin + (i * 14 + col) * unit, y = top - row * unit;
                int v = mesh.currentVertCount;
                mesh.AddVert(new Vector3(x,y), tint, Vector2.zero);
                mesh.AddVert(new Vector3(x+unit,y), tint, Vector2.zero);
                mesh.AddVert(new Vector3(x+unit,y-unit), tint, Vector2.zero);
                mesh.AddVert(new Vector3(x,y-unit), tint, Vector2.zero);
                mesh.AddTriangle(v,v+1,v+2);
                mesh.AddTriangle(v+2,v+3,v);
            }
        }
    }
}
