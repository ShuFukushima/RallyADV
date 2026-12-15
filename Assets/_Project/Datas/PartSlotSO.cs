using UnityEngine;

/// <summary>
/// パーツを装着する「枠（カテゴリ）」1種類を表す ScriptableObject。
/// 同じ枠に属するパーツは車両に1つだけ有効にするために使う
/// </summary>
[CreateAssetMenu(fileName = "PartSlot", menuName = "ScriptableObjects/PartSlot")]
public class PartSlotSO : ScriptableObject
{
    [Tooltip("枠の表示名（例: タイヤ、吸気、サスペンション、ブレーキ、軽量化）")]
    [SerializeField] private string _slotName;

    /// <summary>枠の表示名</summary>
    public string SlotName => _slotName;
}
