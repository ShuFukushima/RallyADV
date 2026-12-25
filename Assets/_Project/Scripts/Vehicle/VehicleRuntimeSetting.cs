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
    /// <summary>前輪1輪あたりの最大フットブレーキトルク（N·m）</summary>
    private float _frontMaxBrakeTorque;
    /// <summary>後輪1輪あたりの最大フットブレーキトルク（N·m）</summary>
    private float _rearMaxBrakeTorque;
    /// <summary>最大サイドブレーキトルク（N·m）</summary>
    private float _maxSideBrakeTorque;
    /// <summary>ホイールベース（m）</summary>
    private float _wheelbase;
    /// <summary>フロントトレッド（m）</summary>
    private float _frontTrack;
    /// <summary>実車諸元モードが有効か</summary>
    private bool _useRealCarSpecs;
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
    /// <summary>前輪サスペンションのバネ定数（N/m）</summary>
    private float _frontSpring;
    /// <summary>後輪サスペンションのバネ定数（N/m）</summary>
    private float _rearSpring;
    /// <summary>前輪サスペンションの減衰係数（N·s/m）</summary>
    private float _frontDamper;
    /// <summary>後輪サスペンションの減衰係数（N·s/m）</summary>
    private float _rearDamper;
    /// <summary>前アンチロールバーの剛性（N/m）</summary>
    private float _frontAntiRollStiffness;
    /// <summary>後アンチロールバーの剛性（N/m）</summary>
    private float _rearAntiRollStiffness;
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
    /// <summary>互換用：前輪1輪あたりの最大フットブレーキトルク（N·m）を返す</summary>
    public float MaxBrakeTorque => _frontMaxBrakeTorque;
    /// <summary>前輪1輪あたりの最大フットブレーキトルク（N·m）</summary>
    public float FrontMaxBrakeTorque => _frontMaxBrakeTorque;
    /// <summary>後輪1輪あたりの最大フットブレーキトルク（N·m）</summary>
    public float RearMaxBrakeTorque => _rearMaxBrakeTorque;
    public float MaxSideBrakeTorque => _maxSideBrakeTorque;
    /// <summary>ホイールベース（m）</summary>
    public float Wheelbase => _wheelbase;
    /// <summary>フロントトレッド（m）</summary>
    public float FrontTrack => _frontTrack;
    /// <summary>実車諸元モードが有効か</summary>
    public bool UseRealCarSpecs => _useRealCarSpecs;
    public bool[] AxleMotor => _axleMotor;
    public bool[] AxleSteering => _axleSteering;

    // WheelCollider 設定
    public float WheelRadius => _wheelRadius;
    public float WheelDampingRate => _wheelDampingRate;
    public float SuspensionDistance => _suspensionDistance;
    /// <summary>互換用：前輪サスペンションのバネ定数（N/m）を返す</summary>
    public float Spring => _frontSpring;
    /// <summary>前輪サスペンションのバネ定数（N/m）</summary>
    public float FrontSpring => _frontSpring;
    /// <summary>後輪サスペンションのバネ定数（N/m）</summary>
    public float RearSpring => _rearSpring;
    /// <summary>互換用：前輪サスペンションの減衰係数（N·s/m）を返す</summary>
    public float Damper => _frontDamper;
    /// <summary>前輪サスペンションの減衰係数（N·s/m）</summary>
    public float FrontDamper => _frontDamper;
    /// <summary>後輪サスペンションの減衰係数（N·s/m）</summary>
    public float RearDamper => _rearDamper;
    /// <summary>前アンチロールバーの剛性（N/m）</summary>
    public float FrontAntiRollStiffness => _frontAntiRollStiffness;
    /// <summary>後アンチロールバーの剛性（N/m）</summary>
    public float RearAntiRollStiffness => _rearAntiRollStiffness;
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
            // 未設定時でも 0 や null で物理計算やカーブ評価が壊れないよう安全な初期値を入れる
            _frontSpring = 100f;
            _rearSpring = 100f;
            _frontDamper = 10f;
            _rearDamper = 10f;
            _frontAntiRollStiffness = 0f;
            _rearAntiRollStiffness = 0f;
            _frontMaxBrakeTorque = 0f;
            _rearMaxBrakeTorque = 0f;
            _engineTorqueMultiplier = 1.0f;
            _torqueCurve = CreateFallbackTorqueCurve();
            return;
        }

        // 車両基礎設定をコピーする（配列は元アセットを汚さないよう複製する）
        _mass = baseSetting.Mass;
        _centerOfMass = baseSetting.CenterOfMass;
        _maxSteeringAngle = baseSetting.MaxSteeringAngle;
        _maxSideBrakeTorque = baseSetting.MaxSideBrakeTorque;
        _wheelbase = baseSetting.Wheelbase;
        _frontTrack = baseSetting.FrontTrack;
        _useRealCarSpecs = baseSetting.UseRealCarSpecs;
        _axleMotor = baseSetting.AxleMotor != null ? (bool[])baseSetting.AxleMotor.Clone() : Array.Empty<bool>();
        _axleSteering = baseSetting.AxleSteering != null ? (bool[])baseSetting.AxleSteering.Clone() : Array.Empty<bool>();

        // WheelCollider 設定をコピーする
        _wheelRadius = baseSetting.WheelRadius;
        _wheelDampingRate = baseSetting.WheelDampingRate;
        _suspensionDistance = baseSetting.SuspensionDistance;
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

        // 実車諸元モードがオンなら公開諸元と基本指標から物理値を自動算出する
        if (baseSetting.UseRealCarSpecs)
        {
            // ゼロ除算や極端な設定値を防ぐための異常値ガード
            float safeMass = Mathf.Max(100f, baseSetting.Mass);
            float safeFrontDist = Mathf.Clamp(baseSetting.FrontWeightDistribution, 0.30f, 0.75f);
            float safeWheelbase = Mathf.Max(1.0f, baseSetting.Wheelbase);
            float safeFrontFreq = Mathf.Max(0.5f, baseSetting.FrontRideFrequencyHz);
            float safeRearFreq = Mathf.Max(0.5f, baseSetting.RearRideFrequencyHz);
            float safeDampRatio = Mathf.Max(0.1f, baseSetting.DampingRatio);
            float safeDecelG = Mathf.Max(0.1f, baseSetting.BrakeMaxDecelG);
            float safeBrakeBias = Mathf.Clamp(baseSetting.FrontBrakeBias, 0.50f, 0.90f);
            _wheelbase = safeWheelbase;

            // 1. タイヤ半径 = リム半径 + タイヤサイドウォール高さ
            float sidewallM = (baseSetting.TireWidthMm * 0.001f) * (baseSetting.TireAspectRatio * 0.01f);
            float rimRadiusM = (baseSetting.RimDiameterInch * 0.0254f) * 0.5f;
            _wheelRadius = Mathf.Max(0.1f, rimRadiusM + sidewallM);

            // 2. 最大舵角（最小回転半径とホイールベース・トレッドからアッカーマン幾何学で逆算）
            float rSqMinusLSq = baseSetting.MinTurningRadius * baseSetting.MinTurningRadius - safeWheelbase * safeWheelbase;
            if (rSqMinusLSq > 0.01f)
            {
                float rRear = Mathf.Sqrt(rSqMinusLSq) - baseSetting.FrontTrack * 0.5f;
                // 有効な旋回半径が求まる場合のみ角度へ換算し、そうでなければ安全な 35 度へ戻す
                if (rRear > 0.1f)
                {
                    _maxSteeringAngle = Mathf.Clamp(Mathf.Atan(safeWheelbase / rRear) * Mathf.Rad2Deg, 10f, 60f);
                }
                else
                {
                    _maxSteeringAngle = 35f;
                }
            }
            else
            {
                _maxSteeringAngle = 35f;
            }

            // 3. 重心位置（前軸重量配分が 0.5 より大きいほど前寄り＝ +Z 方向）
            float comZ = (safeFrontDist - 0.5f) * safeWheelbase;
            _centerOfMass = new Vector3(baseSetting.CenterOfMass.x, baseSetting.CenterOfMass.y, comZ);

            // 4. 前後別サスペンション（1輪あたりばね上質量と固有振動数・減衰比から算出）
            // バネ定数 k = m × (2πf)²、ダンパー c = 2ζ√(km)
            float frontCornerMass = Mathf.Max(20f, safeMass * safeFrontDist * 0.5f);
            float rearCornerMass = Mathf.Max(20f, safeMass * (1f - safeFrontDist) * 0.5f);
            float twoPiFront = 2f * Mathf.PI * safeFrontFreq;
            float twoPiRear = 2f * Mathf.PI * safeRearFreq;
            _frontSpring = Mathf.Max(100f, frontCornerMass * twoPiFront * twoPiFront);
            _rearSpring = Mathf.Max(100f, rearCornerMass * twoPiRear * twoPiRear);
            _frontDamper = Mathf.Max(10f, 2f * safeDampRatio * Mathf.Sqrt(_frontSpring * frontCornerMass));
            _rearDamper = Mathf.Max(10f, 2f * safeDampRatio * Mathf.Sqrt(_rearSpring * rearCornerMass));

            // 5. 前後別フットブレーキトルク（総制動力 × タイヤ半径 を前後配分して左右2輪で等分）
            float totalBrakeForceN = safeMass * 9.80665f * safeDecelG;
            float totalBrakeTorqueNm = totalBrakeForceN * _wheelRadius;
            _frontMaxBrakeTorque = Mathf.Max(0f, (totalBrakeTorqueNm * safeBrakeBias) * 0.5f);
            _rearMaxBrakeTorque = Mathf.Max(0f, (totalBrakeTorqueNm * (1f - safeBrakeBias)) * 0.5f);

            // 6. トルクカーブ自動生成（オンかつ公称値の関係が正常なときのみ生成）
            if (baseSetting.AutoGenerateTorqueCurve &&
                baseSetting.PeakPowerRPM > baseSetting.PeakTorqueRPM &&
                baseSetting.PeakTorqueRPM > baseSetting.IdleRPM &&
                baseSetting.IdleRPM > 0f &&
                baseSetting.PeakPowerPs > 0f &&
                baseSetting.PeakTorqueNm > 0f)
            {
                // 最高出力点のトルク(N·m) = 出力(W) ÷ 角速度(rad/s)（1 PS = 735.49875 W）
                float torqueAtPeakPower = (baseSetting.PeakPowerPs * 735.49875f) / (2f * Mathf.PI * baseSetting.PeakPowerRPM / 60f);
                float redlineRPM = Mathf.Max(baseSetting.RevLimitRPM, baseSetting.PeakPowerRPM + 200f);
                Keyframe[] keys = new Keyframe[]
                {
                    new Keyframe(0f, baseSetting.PeakTorqueNm * 0.35f),
                    new Keyframe(baseSetting.IdleRPM, baseSetting.PeakTorqueNm * 0.55f),
                    new Keyframe(baseSetting.PeakTorqueRPM, baseSetting.PeakTorqueNm),
                    new Keyframe(baseSetting.PeakPowerRPM, torqueAtPeakPower),
                    new Keyframe(redlineRPM, torqueAtPeakPower * 0.90f)
                };
                AnimationCurve generatedCurve = new AnimationCurve(keys);
                for (int i = 0; i < generatedCurve.length; i++)
                {
                    generatedCurve.SmoothTangents(i, 0f);
                }
                _torqueCurve = generatedCurve;
            }
        }
        else
        {
            // 手入力モードでは既存の単一値を前後それぞれへそのまま設定する
            _frontSpring = baseSetting.Spring;
            _rearSpring = baseSetting.Spring;
            _frontDamper = baseSetting.Damper;
            _rearDamper = baseSetting.Damper;
            _frontMaxBrakeTorque = baseSetting.MaxBrakeTorque;
            _rearMaxBrakeTorque = baseSetting.MaxBrakeTorque;
        }

        // 仕様書 S005 の 3-3: 算出またはコピーした前後バネ定数に対する比率からアンチロールバー剛性を求める
        _frontAntiRollStiffness = Mathf.Max(0f, _frontSpring * Mathf.Max(0f, baseSetting.FrontAntiRollRatio));
        _rearAntiRollStiffness = Mathf.Max(0f, _rearSpring * Mathf.Max(0f, baseSetting.RearAntiRollRatio));

        // トルクカーブが未設定のまま残った場合は、EngineModel での NullReferenceException を防ぐ安全カーブを入れる
        if (_torqueCurve == null)
        {
            _torqueCurve = CreateFallbackTorqueCurve();
        }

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

        // 最終値 = 基準値 * 乗算の積 + 加算の和 として各項目を更新し、安全ガードでクランプする（前後別項目は両方に適用）
        _mass = Mathf.Max(100f, CalculateFinalStat(_mass, VehicleStatType.Mass, multiplyFactors, addOffsets));
        _frontMaxBrakeTorque = Mathf.Max(0f, CalculateFinalStat(_frontMaxBrakeTorque, VehicleStatType.MaxBrakeTorque, multiplyFactors, addOffsets));
        _rearMaxBrakeTorque = Mathf.Max(0f, CalculateFinalStat(_rearMaxBrakeTorque, VehicleStatType.MaxBrakeTorque, multiplyFactors, addOffsets));
        _maxSideBrakeTorque = Mathf.Max(0f, CalculateFinalStat(_maxSideBrakeTorque, VehicleStatType.MaxSideBrakeTorque, multiplyFactors, addOffsets));
        _maxSteeringAngle = Mathf.Clamp(CalculateFinalStat(_maxSteeringAngle, VehicleStatType.MaxSteeringAngle, multiplyFactors, addOffsets), 0f, 80f);

        _frontSpring = Mathf.Max(100f, CalculateFinalStat(_frontSpring, VehicleStatType.Spring, multiplyFactors, addOffsets));
        _rearSpring = Mathf.Max(100f, CalculateFinalStat(_rearSpring, VehicleStatType.Spring, multiplyFactors, addOffsets));
        _frontDamper = Mathf.Max(10f, CalculateFinalStat(_frontDamper, VehicleStatType.Damper, multiplyFactors, addOffsets));
        _rearDamper = Mathf.Max(10f, CalculateFinalStat(_rearDamper, VehicleStatType.Damper, multiplyFactors, addOffsets));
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
    /// 開発用の一括調整倍率を最終値へ適用し、下限ガードでクランプする。
    /// VehicleTuningController.BuildRuntimeSetting または CarController.ApplyVehicleSettings から呼び出す
    /// </summary>
    /// <param name="devTuning">開発用一括調整アセット（null なら何もしない）</param>
    public void ApplyDevTuning(DevVehicleTuningSO devTuning)
    {
        if (devTuning == null)
        {
            return;
        }

        // 前後ブレーキ・前後サスペンション・エンジン発生トルクへ開発用全体倍率を掛ける
        _frontMaxBrakeTorque = Mathf.Max(0f, _frontMaxBrakeTorque * devTuning.GlobalBrakeMultiplier);
        _rearMaxBrakeTorque = Mathf.Max(0f, _rearMaxBrakeTorque * devTuning.GlobalBrakeMultiplier);
        _frontSpring = Mathf.Max(100f, _frontSpring * devTuning.GlobalSuspensionStiffnessMultiplier);
        _rearSpring = Mathf.Max(100f, _rearSpring * devTuning.GlobalSuspensionStiffnessMultiplier);
        _frontDamper = Mathf.Max(10f, _frontDamper * devTuning.GlobalSuspensionDamperMultiplier);
        _rearDamper = Mathf.Max(10f, _rearDamper * devTuning.GlobalSuspensionDamperMultiplier);
        _engineTorqueMultiplier = Mathf.Max(0.1f, _engineTorqueMultiplier * devTuning.GlobalEngineTorqueMultiplier);

        // 仕様書 S005 の 3-3: アンチロールバーの有効フラグと全体倍率を反映する
        if (devTuning.EnableAntiRollBar)
        {
            float antiRollMultiplier = Mathf.Max(0f, devTuning.GlobalAntiRollMultiplier);
            _frontAntiRollStiffness = Mathf.Max(0f, _frontAntiRollStiffness * antiRollMultiplier);
            _rearAntiRollStiffness = Mathf.Max(0f, _rearAntiRollStiffness * antiRollMultiplier);
        }
        else
        {
            _frontAntiRollStiffness = 0f;
            _rearAntiRollStiffness = 0f;
        }
    }

    /// <summary>
    /// トルクカーブ未設定時に NullReferenceException を防ぐ安全な定数カーブを生成する。
    /// VehicleRuntimeSetting のコンストラクタから呼び出す
    /// </summary>
    /// <returns>0〜7000 RPM で 10 N·m を返すフォールバック用 AnimationCurve</returns>
    private static AnimationCurve CreateFallbackTorqueCurve()
    {
        // 仕様書 S004 の 3-3: (0, 10)〜(7000, 10) の定数カーブを返す
        return new AnimationCurve(
            new Keyframe(0f, 10f),
            new Keyframe(7000f, 10f));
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
