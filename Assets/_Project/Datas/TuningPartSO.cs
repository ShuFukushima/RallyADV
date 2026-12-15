using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// チューニングパーツで変更できる車両性能項目の種類。
/// Unity は列挙型を整数番号でアセットに保存するため、既存項目の番号は変更せず、追加は必ず末尾に行う
/// </summary>
public enum VehicleStatType
{
    Mass = 0,
    MaxBrakeTorque = 1,
    MaxSideBrakeTorque = 2,
    MaxSteeringAngle = 3,
    Spring = 4,
    Damper = 5,
    SuspensionDistance = 6,
    TargetPosition = 7,
    ForwardStiffness = 8,
    SidewaysStiffness = 9,
    EngineTorqueMultiplier = 10,
    RevLimitRPM = 11,
    MomentOfInertia = 12,
    BaseInternalResistance = 13,
    FinalRatio = 14,
    TransmissionEfficiency = 15,
    MaxClutchTorque = 16
}

/// <summary>
/// 性能値の変更方法（加算または乗算）。
/// Unity は列挙型を整数番号でアセットに保存するため、既存項目の番号は変更せず、追加は必ず末尾に行う
/// </summary>
public enum ModifierType
{
    Add = 0,
    Multiply = 1
}

/// <summary>
/// チューニングパーツが持つ1行分の性能変化定義。TuningPartSO の一覧で使う
/// </summary>
[System.Serializable]
public class StatModifier
{
    [Tooltip("変更する性能項目")]
    [SerializeField] private VehicleStatType _statType;

    [Tooltip("変更のしかた（Add: 加算、Multiply: 乗算）")]
    [SerializeField] private ModifierType _modifierType;

    [Tooltip("変更値（Add なら増減量、Multiply なら倍率）")]
    [SerializeField] private float _value;

    /// <summary>変更する性能項目</summary>
    public VehicleStatType StatType => _statType;

    /// <summary>変更のしかた</summary>
    public ModifierType ModifierType => _modifierType;

    /// <summary>変更値</summary>
    public float Value => _value;
}

/// <summary>
/// チューニングパーツ1個分のデータを持つ ScriptableObject。パーツ1種類につきアセット1つを作成する
/// </summary>
[CreateAssetMenu(fileName = "TuningPart", menuName = "ScriptableObjects/TuningPart")]
public class TuningPartSO : ScriptableObject
{
    [Tooltip("パーツの表示名（空の場合はアセット名を使う）")]
    [SerializeField] private string _partName;

    [Tooltip("このパーツが付く枠（PartSlotSO）")]
    [SerializeField] private PartSlotSO _slot;

    [Tooltip("このパーツで変化する性能項目と値の一覧")]
    [SerializeField] private List<StatModifier> _modifiers = new List<StatModifier>();

    [Tooltip("タイヤ枠のパーツで使うタイヤデータ（タイヤ以外は未割り当てのまま）")]
    [SerializeField] private TireDataSO _tireData;

    /// <summary>パーツの表示名（未入力時はアセット名を返す）</summary>
    public string PartName => string.IsNullOrEmpty(_partName) ? name : _partName;

    /// <summary>このパーツが付く枠</summary>
    public PartSlotSO Slot => _slot;

    /// <summary>このパーツで変化する性能項目の一覧</summary>
    public IReadOnlyList<StatModifier> Modifiers => _modifiers;

    /// <summary>タイヤ枠のパーツが持つタイヤデータ</summary>
    public TireDataSO TireData => _tireData;
}
