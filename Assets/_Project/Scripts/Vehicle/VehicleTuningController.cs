using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 装着しているパーツ一覧から実行時の車両性能（VehicleRuntimeSetting）と選択タイヤを組み立てるコンポーネント。
/// CarController と同じ車の GameObject に付ける
/// </summary>
public class VehicleTuningController : MonoBehaviour
{
    [Tooltip("現在装着しているチューニングパーツ一覧")]
    [SerializeField] private List<TuningPartSO> _equippedParts = new List<TuningPartSO>();

    /// <summary>BuildRuntimeSetting で決定した選択中のタイヤデータ</summary>
    private TireDataSO _selectedTire;

    /// <summary>選択中のタイヤデータ（未選択なら null）</summary>
    public TireDataSO SelectedTire => _selectedTire;

    [Header("表示用")]
    [Tooltip("合算後の車体質量（kg）。Play 中の確認用で、入力しない")]
    [SerializeField] private float _currentMass;

    [Tooltip("合算後の最大ブレーキトルク（N·m）。Play 中の確認用で、入力しない")]
    [SerializeField] private float _currentMaxBrakeTorque;

    [Tooltip("合算後の最大サイドブレーキトルク（N·m）。Play 中の確認用で、入力しない")]
    [SerializeField] private float _currentMaxSideBrakeTorque;

    [Tooltip("合算後のサスペンションバネ定数（N/m）。Play 中の確認用で、入力しない")]
    [SerializeField] private float _currentSpring;

    [Tooltip("合算後のサスペンション減衰係数（N·s/m）。Play 中の確認用で、入力しない")]
    [SerializeField] private float _currentDamper;

    [Tooltip("合算後のエンジン発生トルク倍率。Play 中の確認用で、入力しない")]
    [SerializeField] private float _currentEngineTorqueMultiplier;

    [Tooltip("合算後のレブリミット（RPM）。Play 中の確認用で、入力しない")]
    [SerializeField] private float _currentRevLimitRPM;

    [Tooltip("選択中のタイヤ名（未装着時は基本設定のまま）。Play 中の確認用で、入力しない")]
    [SerializeField] private string _currentTireName;

    /// <summary>
    /// 基準車両設定から装着パーツの効果を合算した VehicleRuntimeSetting を組み立てて返す。
    /// 開発用の一括調整を使わない既存呼び出し元との互換用オーバーロード
    /// </summary>
    /// <param name="baseSetting">基準となる車両設定アセット</param>
    /// <returns>合算済みの実行時設定。baseSetting が null の場合は null</returns>
    public VehicleRuntimeSetting BuildRuntimeSetting(VehicleSettingSO baseSetting)
    {
        return BuildRuntimeSetting(baseSetting, null);
    }

    /// <summary>
    /// 基準車両設定から装着パーツの効果を合算し、続けて開発用一括調整倍率を掛けた VehicleRuntimeSetting を組み立てて返す。
    /// Unity の Awake 実行順に依存しないよう、CarController から呼び出す
    /// </summary>
    /// <param name="baseSetting">基準となる車両設定アセット</param>
    /// <param name="devTuning">開発用一括調整アセット（未設定ならパーツ合算値のみ）</param>
    /// <returns>合算済みの実行時設定。baseSetting が null の場合は null</returns>
    public VehicleRuntimeSetting BuildRuntimeSetting(VehicleSettingSO baseSetting, DevVehicleTuningSO devTuning)
    {
        if (baseSetting == null)
        {
            Debug.LogError("VehicleTuningControllerにVehicleSettingSOが設定されていません");
            return null;
        }

        // 元アセットを汚さないように基準設定を複製した実行時設定を作る
        VehicleRuntimeSetting runtimeSetting = new VehicleRuntimeSetting(baseSetting);

        // 枠（PartSlotSO）ごとに最後に並んでいる有効パーツのインデックスを記録する
        Dictionary<PartSlotSO, int> slotToWinningIndex = new Dictionary<PartSlotSO, int>();
        if (_equippedParts != null)
        {
            for (int i = 0; i < _equippedParts.Count; i++)
            {
                TuningPartSO part = _equippedParts[i];

                // 未割り当て要素または枠が未設定のパーツは常にスキップする
                if (part == null || part.Slot == null)
                {
#if UNITY_EDITOR
                    if (part == null)
                    {
                        Debug.LogWarning($"装着パーツ一覧の {i} 番目が未設定（null）のためスキップしました");
                    }
                    else
                    {
                        Debug.LogWarning($"パーツの枠（Slot）が未設定のためスキップしました: {part.PartName}");
                    }
#endif
                    continue;
                }

                // 同じ枠のパーツが複数ある場合は、後ろに並んでいる方で上書きする
                if (slotToWinningIndex.ContainsKey(part.Slot))
                {
#if UNITY_EDITOR
                    Debug.LogWarning($"同じパーツ枠が重複しています: {part.Slot.SlotName}({part.PartName})");
#endif
                }
                slotToWinningIndex[part.Slot] = i;
            }
        }

        // 有効になったパーツを装着リストの並び順でたどり、性能変化とタイヤを集める
        List<StatModifier> allModifiers = new List<StatModifier>();
        TireDataSO selectedTire = null;

        if (_equippedParts != null)
        {
            for (int i = 0; i < _equippedParts.Count; i++)
            {
                TuningPartSO part = _equippedParts[i];
                if (part == null || part.Slot == null)
                {
                    continue;
                }

                // 同じ枠で後ろのパーツに上書きされた要素は除外する
                if (!slotToWinningIndex.TryGetValue(part.Slot, out int winningIndex) || winningIndex != i)
                {
                    continue;
                }

                // パーツが持つ性能変化のうち null 要素を除いて合算リストへ追加する
                if (part.Modifiers != null)
                {
                    for (int m = 0; m < part.Modifiers.Count; m++)
                    {
                        StatModifier modifier = part.Modifiers[m];
                        if (modifier != null)
                        {
                            allModifiers.Add(modifier);
                        }
                    }
                }

                // 複数枠にタイヤがある場合は、Dictionary 順ではなく装着リストの後ろ側を優先する
                if (part.TireData != null)
                {
                    selectedTire = part.TireData;
                }
            }
        }

        // 集めた性能変化を実行時設定へ合算する
        runtimeSetting.ApplyModifiers(allModifiers);

        // 開発用の一括調整アセットが渡されていれば、パーツ合算後の最終値へ全体倍率を掛ける
        if (devTuning != null)
        {
            runtimeSetting.ApplyDevTuning(devTuning);
        }

        // 決定したタイヤと Inspector 表示用フィールド（前後別項目の代表値は前輪側）を更新する
        _selectedTire = selectedTire;
        _currentMass = runtimeSetting.Mass;
        _currentMaxBrakeTorque = runtimeSetting.FrontMaxBrakeTorque;
        _currentMaxSideBrakeTorque = runtimeSetting.MaxSideBrakeTorque;
        _currentSpring = runtimeSetting.FrontSpring;
        _currentDamper = runtimeSetting.FrontDamper;
        _currentEngineTorqueMultiplier = runtimeSetting.EngineTorqueMultiplier;
        _currentRevLimitRPM = runtimeSetting.RevLimitRPM;
        _currentTireName = _selectedTire != null ? _selectedTire.name : "基本設定のまま";

        return runtimeSetting;
    }
}
