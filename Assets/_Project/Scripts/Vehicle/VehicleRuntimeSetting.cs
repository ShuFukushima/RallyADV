using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 元の VehicleSettingSO アセットを書き換えずに、実行時だけの合算後車両性能を保持する純粋 C# クラス。
/// VehicleTuningController または CarController から生成して各モデルへ渡す
/// </summary>
public class VehicleRuntimeSetting
{
    // 車両基礎設定
    /// <summary>車体質量（kg）</summary>
    private float _mass;
    /// <summary>重心位置のローカルオフセット（m）</summary>
    private Vector3 _centerOfMass;
    /// <summary>最大舵角（度）</summary>
    private float _maxSteeringAngle;
    /// <summary>最大フットブレーキトルク（N·m）</summary>
    private float _maxBrakeTorque;
    /// <summary>最大サイドブレーキトルク（N·m）</summary>
    private float _maxSideBrakeTorque;
    /// <summary>車軸ごとの駆動輪フラグ配列</summary>
    private bool[] _axleMotor;
    /// <summary>車軸ごとの操舵輪フラグ配列</summary>
    private bool[] _axleSteering;

    // WheelCollider 設定
    /// <summary>ホイール半径（m）</summary>
    private float _wheelRadius;
    /// <summary>ホイールの減衰率</summary>
    private float _wheelDampingRate;
    /// <summary>サスペンションのストローク量（m）</summary>
    private float _suspensionDistance;
    /// <summary>サスペンションのバネ定数（N/m）</summary>
    private float _spring;
    /// <summary>サスペンションの減衰係数（N·s/m）</summary>
    private float _damper;
    /// <summary>サスペンションの目標位置（0〜1）</summary>
    private float _targetPosition;
    /// <summary>前後摩擦カーブの極大スリップ</summary>
    private float _forwardExtremumSlip;
    /// <summary>前後摩擦カーブの極大値</summary>
    private float _forwardExtremumValue;
    /// <summary>前後摩擦カーブの漸近スリップ</summary>
    private float _forwardAsymptoteSlip;
    /// <summary>前後摩擦カーブの漸近値</summary>
    private float _forwardAsymptoteValue;
    /// <summary>前後摩擦の基本倍率（stiffness）</summary>
    private float _forwardStiffness;
    /// <summary>横摩擦カーブの極大スリップ</summary>
    private float _sidewaysExtremumSlip;
    /// <summary>横摩擦カーブの極大値</summary>
    private float _sidewaysExtremumValue;
    /// <summary>横摩擦カーブの漸近スリップ</summary>
    private float _sidewaysAsymptoteSlip;
    /// <summary>横摩擦カーブの漸近値</summary>
    private float _sidewaysAsymptoteValue;
    /// <summary>横摩擦の基本倍率（stiffness）</summary>
    private float _sidewaysStiffness;

    // エンジン設定
    /// <summary>エンジン回転数とトルクの対応カーブ（複製済み）</summary>
    private AnimationCurve _torqueCurve;
    /// <summary>アイドル回転数（RPM）</summary>
    private float _idleRPM;
    /// <summary>アイドル維持用スロットル開度</summary>
    private float _idleThrottle;
    /// <summary>レブリミット回転数（RPM）</summary>
    private float _revLimitRPM;
    /// <summary>エンジンの慣性モーメント（kg·m²）</summary>
    private float _momentOfInertia;
    /// <summary>エンジンの基礎内部抵抗（N·m）</summary>
    private float _baseInternalResistance;
    /// <summary>回転数に応じた内部抵抗の増加係数（N·m/RPM）</summary>
    private float _coefficientInternalResistance;
    /// <summary>エンジン発生トルクの倍率（基準 1.0）</summary>
    private float _engineTorqueMultiplier = 1.0f;

    // ドライブトレイン設定
    /// <summary>各ギアのギア比配列（複製済み）</summary>
    private float[] _gearsRatio;
    /// <summary>ファイナルギア比</summary>
    private float _finalRatio;
    /// <summary>動力伝達効率（0〜1）</summary>
    private float _transmissionEfficiency;
    /// <summary>クラッチの回転差トルク係数（N·m/RPM）</summary>
    private float _clutchCoefficient;
    /// <summary>最大クラッチ伝達トルク（N·m）</summary>
    private float _maxClutchTorque;
    /// <summary>クラッチ接続開始回転数（RPM）</summary>
    private float _clutchEngageStartRPM;
    /// <summary>クラッチ完全接続回転数（RPM）</summary>
    private float _clutchFullEngageRPM;
    /// <summary>AT シフトアップ判定回転数（RPM）</summary>
    private float _atShiftUpRPM;
    /// <summary>AT シフトダウン判定回転数（RPM）</summary>
    private float _atShiftDownRPM;
    /// <summary>AT シフト後の待機時間（秒）</summary>
    private float _shiftWaitTime;

    // ===== プロパティ =====

    // 車両基礎設定
    public float Mass => _mass;
    public Vector3 CenterOfMass => _centerOfMass;
    public float MaxSteeringAngle => _maxSteeringAngle;
    public float MaxBrakeTorque => _maxBrakeTorque;
    public float MaxSideBrakeTorque => _maxSideBrakeTorque;
    public bool[] AxleMotor => _axleMotor;
    public bool[] AxleSteering => _axleSteering;

    // WheelCollider 設定
    public float WheelRadius => _wheelRadius;
    public float WheelDampingRate => _wheelDampingRate;
    public float SuspensionDistance => _suspensionDistance;
    public float Spring => _spring;
    public float Damper => _damper;
    public float TargetPosition => _targetPosition;
    public float ForwardExtremumSlip => _forwardExtremumSlip;
    public float ForwardExtremumValue => _forwardExtremumValue;
    public float ForwardAsymptoteSlip => _forwardAsymptoteSlip;
    public float ForwardAsymptoteValue => _forwardAsymptoteValue;
    public float ForwardStiffness => _forwardStiffness;
    public float SidewaysExtremumSlip => _sidewaysExtremumSlip;
    public float SidewaysExtremumValue => _sidewaysExtremumValue;
    public float SidewaysAsymptoteSlip => _sidewaysAsymptoteSlip;
    public float SidewaysAsymptoteValue => _sidewaysAsymptoteValue;
    public float SidewaysStiffness => _sidewaysStiffness;

    // エンジン設定
    public AnimationCurve TorqueCurve => _torqueCurve;
    public float IdleRPM => _idleRPM;
    public float IdleThrottle => _idleThrottle;
    public float RevLimitRPM => _revLimitRPM;
    public float MomentOfInertia => _momentOfInertia;
    public float BaseInternalResistance => _baseInternalResistance;
    public float CoefficientInternalResistance => _coefficientInternalResistance;
    public float EngineTorqueMultiplier => _engineTorqueMultiplier;

    // ドライブトレイン設定
    public float[] GearsRatio => _gearsRatio;
    public float FinalRatio => _finalRatio;
    public float TransmissionEfficiency => _transmissionEfficiency;
    public float ClutchCoefficient => _clutchCoefficient;
    public float MaxClutchTorque => _maxClutchTorque;
    public float ClutchEngageStartRPM => _clutchEngageStartRPM;
    public float ClutchFullEngageRPM => _clutchFullEngageRPM;
    public float AtShiftUpRPM => _atShiftUpRPM;
    public float AtShiftDownRPM => _atShiftDownRPM;
    public float ShiftWaitTime => _shiftWaitTime;

    /// <summary>
    /// 基準の VehicleSettingSO を複製して実行時性能を初期化する。
    /// VehicleTuningController.BuildRuntimeSetting または CarController.Awake から呼び出す
    /// </summary>
    /// <param name="baseSetting">コピー元となる基準車両設定アセット</param>
    public VehicleRuntimeSetting(VehicleSettingSO baseSetting)
    {
        if (baseSetting == null)
        {
            Debug.LogError("VehicleRuntimeSettingにVehicleSettingSOが設定されていません");
            _axleMotor = Array.Empty<bool>();
            _axleSteering = Array.Empty<bool>();
            _gearsRatio = Array.Empty<float>();
            return;
        }

        // 車両基礎設定をコピーする（配列は元アセットを汚さないよう複製する）
        _mass = baseSetting.Mass;
        _centerOfMass = baseSetting.CenterOfMass;
        _maxSteeringAngle = baseSetting.MaxSteeringAngle;
        _maxBrakeTorque = baseSetting.MaxBrakeTorque;
        _maxSideBrakeTorque = baseSetting.MaxSideBrakeTorque;
        _axleMotor = baseSetting.AxleMotor != null ? (bool[])baseSetting.AxleMotor.Clone() : Array.Empty<bool>();
        _axleSteering = baseSetting.AxleSteering != null ? (bool[])baseSetting.AxleSteering.Clone() : Array.Empty<bool>();

        // WheelCollider 設定をコピーする
        _wheelRadius = baseSetting.WheelRadius;
        _wheelDampingRate = baseSetting.WheelDampingRate;
        _suspensionDistance = baseSetting.SuspensionDistance;
        _spring = baseSetting.Spring;
        _damper = baseSetting.Damper;
        _targetPosition = baseSetting.TargetPosition;
        _forwardExtremumSlip = baseSetting.ForwardExtremumSlip;
        _forwardExtremumValue = baseSetting.ForwardExtremumValue;
        _forwardAsymptoteSlip = baseSetting.ForwardAsymptoteSlip;
        _forwardAsymptoteValue = baseSetting.ForwardAsymptoteValue;
        _forwardStiffness = baseSetting.ForwardStiffness;
        _sidewaysExtremumSlip = baseSetting.SidewaysExtremumSlip;
        _sidewaysExtremumValue = baseSetting.SidewaysExtremumValue;
        _sidewaysAsymptoteSlip = baseSetting.SidewaysAsymptoteSlip;
        _sidewaysAsymptoteValue = baseSetting.SidewaysAsymptoteValue;
        _sidewaysStiffness = baseSetting.SidewaysStiffness;

        // エンジン設定をコピーする（TorqueCurve は元アセットに影響しないよう新しく複製する）
        if (baseSetting.TorqueCurve != null)
        {
            _torqueCurve = new AnimationCurve(baseSetting.TorqueCurve.keys);
            _torqueCurve.preWrapMode = baseSetting.TorqueCurve.preWrapMode;
            _torqueCurve.postWrapMode = baseSetting.TorqueCurve.postWrapMode;
        }
        _idleRPM = baseSetting.IdleRPM;
        _idleThrottle = baseSetting.IdleThrottle;
        _revLimitRPM = baseSetting.RevLimitRPM;
        _momentOfInertia = baseSetting.MomentOfInertia;
        _baseInternalResistance = baseSetting.BaseInternalResistance;
        _coefficientInternalResistance = baseSetting.CoefficientInternalResistance;
        _engineTorqueMultiplier = 1.0f;

        // ドライブトレイン設定をコピーする（GearsRatio は元アセットを汚さないよう複製する）
        _gearsRatio = baseSetting.GearsRatio != null ? (float[])baseSetting.GearsRatio.Clone() : Array.Empty<float>();
        _finalRatio = baseSetting.FinalRatio;
        _transmissionEfficiency = baseSetting.TransmissionEfficiency;
        _clutchCoefficient = baseSetting.ClutchCoefficient;
        _maxClutchTorque = baseSetting.MaxClutchTorque;
        _clutchEngageStartRPM = baseSetting.ClutchEngageStartRPM;
        _clutchFullEngageRPM = baseSetting.ClutchFullEngageRPM;
        _atShiftUpRPM = baseSetting.AtShiftUpRPM;
        _atShiftDownRPM = baseSetting.AtShiftDownRPM;
        _shiftWaitTime = baseSetting.ShiftWaitTime;
    }

    /// <summary>
    /// 有効な全パーツの StatModifier を合算し、最後に各項目へ安全ガードを掛けて確定する。
    /// VehicleTuningController.BuildRuntimeSetting から呼び出す
    /// </summary>
    /// <param name="allModifiers">合算対象となる全パーツの性能変更リスト</param>
    public void ApplyModifiers(IReadOnlyList<StatModifier> allModifiers)
    {
        if (allModifiers == null)
        {
            return;
        }

        // 並び順で結果が変わらないよう、項目ごとに乗算の積と加算の和を分けて集計する
        Dictionary<VehicleStatType, float> multiplyFactors = new Dictionary<VehicleStatType, float>();
        Dictionary<VehicleStatType, float> addOffsets = new Dictionary<VehicleStatType, float>();

        for (int i = 0; i < allModifiers.Count; i++)
        {
            StatModifier modifier = allModifiers[i];
            if (modifier == null)
            {
                continue;
            }

            if (modifier.ModifierType == ModifierType.Multiply)
            {
                float currentProduct = multiplyFactors.TryGetValue(modifier.StatType, out float existingProduct)
                    ? existingProduct
                    : 1.0f;
                multiplyFactors[modifier.StatType] = currentProduct * modifier.Value;
            }
            else if (modifier.ModifierType == ModifierType.Add)
            {
                float currentSum = addOffsets.TryGetValue(modifier.StatType, out float existingSum)
                    ? existingSum
                    : 0.0f;
                addOffsets[modifier.StatType] = currentSum + modifier.Value;
            }
        }

        // 最終値 = 基準値 * 乗算の積 + 加算の和 として各項目を更新し、仕様書 S002 の仮安全ガードでクランプする
        _mass = Mathf.Max(100f, CalculateFinalStat(_mass, VehicleStatType.Mass, multiplyFactors, addOffsets));
        _maxBrakeTorque = Mathf.Max(0f, CalculateFinalStat(_maxBrakeTorque, VehicleStatType.MaxBrakeTorque, multiplyFactors, addOffsets));
        _maxSideBrakeTorque = Mathf.Max(0f, CalculateFinalStat(_maxSideBrakeTorque, VehicleStatType.MaxSideBrakeTorque, multiplyFactors, addOffsets));
        _maxSteeringAngle = Mathf.Clamp(CalculateFinalStat(_maxSteeringAngle, VehicleStatType.MaxSteeringAngle, multiplyFactors, addOffsets), 0f, 80f);

        _spring = Mathf.Max(100f, CalculateFinalStat(_spring, VehicleStatType.Spring, multiplyFactors, addOffsets));
        _damper = Mathf.Max(10f, CalculateFinalStat(_damper, VehicleStatType.Damper, multiplyFactors, addOffsets));
        _suspensionDistance = Mathf.Clamp(CalculateFinalStat(_suspensionDistance, VehicleStatType.SuspensionDistance, multiplyFactors, addOffsets), 0.01f, 1.0f);
        _targetPosition = Mathf.Clamp(CalculateFinalStat(_targetPosition, VehicleStatType.TargetPosition, multiplyFactors, addOffsets), 0f, 1f);

        _forwardStiffness = Mathf.Max(0.1f, CalculateFinalStat(_forwardStiffness, VehicleStatType.ForwardStiffness, multiplyFactors, addOffsets));
        _sidewaysStiffness = Mathf.Max(0.1f, CalculateFinalStat(_sidewaysStiffness, VehicleStatType.SidewaysStiffness, multiplyFactors, addOffsets));

        _engineTorqueMultiplier = Mathf.Max(0.1f, CalculateFinalStat(_engineTorqueMultiplier, VehicleStatType.EngineTorqueMultiplier, multiplyFactors, addOffsets));
        _revLimitRPM = Mathf.Max(1000f, CalculateFinalStat(_revLimitRPM, VehicleStatType.RevLimitRPM, multiplyFactors, addOffsets));
        _momentOfInertia = Mathf.Clamp(CalculateFinalStat(_momentOfInertia, VehicleStatType.MomentOfInertia, multiplyFactors, addOffsets), 0.001f, 1f);
        _baseInternalResistance = Mathf.Max(0f, CalculateFinalStat(_baseInternalResistance, VehicleStatType.BaseInternalResistance, multiplyFactors, addOffsets));

        _finalRatio = Mathf.Max(0.1f, CalculateFinalStat(_finalRatio, VehicleStatType.FinalRatio, multiplyFactors, addOffsets));
        _transmissionEfficiency = Mathf.Clamp(CalculateFinalStat(_transmissionEfficiency, VehicleStatType.TransmissionEfficiency, multiplyFactors, addOffsets), 0f, 1f);
        _maxClutchTorque = Mathf.Max(0f, CalculateFinalStat(_maxClutchTorque, VehicleStatType.MaxClutchTorque, multiplyFactors, addOffsets));
    }

    /// <summary>
    /// 基準値に乗算の積と加算の和を適用した最終値を計算する。ApplyModifiers から呼び出す
    /// </summary>
    /// <param name="baseValue">基準となる設定値</param>
    /// <param name="statType">計算対象の性能項目</param>
    /// <param name="multiplyFactors">項目ごとの乗算合計マップ</param>
    /// <param name="addOffsets">項目ごとの加算合計マップ</param>
    /// <returns>クランプ前の合算後性能値</returns>
    private float CalculateFinalStat(
        float baseValue,
        VehicleStatType statType,
        Dictionary<VehicleStatType, float> multiplyFactors,
        Dictionary<VehicleStatType, float> addOffsets)
    {
        float multiplyFactor = multiplyFactors.TryGetValue(statType, out float factor) ? factor : 1.0f;
        float addOffset = addOffsets.TryGetValue(statType, out float offset) ? offset : 0.0f;
        // 仕様書 S002 の 3. VehicleRuntimeSetting: 最終値 = 基準値 * 乗算の積 + 加算の和
        return baseValue * multiplyFactor + addOffset;
    }
}
