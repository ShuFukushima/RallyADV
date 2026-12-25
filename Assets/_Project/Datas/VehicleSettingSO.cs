using UnityEngine;

[CreateAssetMenu(fileName = "VehicleSetting.cs", menuName = "ScriptableObjects/VehicleSetting")]
public class VehicleSettingSO : ScriptableObject
{
    [Header("車両基礎設定")]
    [SerializeField] private float _mass;
    [SerializeField] private Vector3 _centerOfMass;
    [SerializeField] private float _maxSteeringAngle;
    [SerializeField] private float _maxBrakeTorque;
    [SerializeField] private float _maxSideBrakeTorque;
    [SerializeField] private bool[] _axleMotor;
    [SerializeField] private bool[] _axleSteering;

    [Header("WheelCollider設定")]
    [SerializeField] private float _wheelRadius;
    [SerializeField] private float _wheelDampingRate;
    [SerializeField] private float _suspensionDistance;

    [Header("サスペンション（Suspension Spring）")]
    [SerializeField] private float _spring;
    [SerializeField] private float _damper;
    [SerializeField] private float _targetPosition;

    [Header("前後方向の摩擦（Forward Friction）")]
    [SerializeField] private float _forwardExtremumSlip;
    [SerializeField] private float _forwardExtremumValue;
    [SerializeField] private float _forwardAsymptoteSlip;
    [SerializeField] private float _forwardAsymptoteValue;
    [SerializeField] private float _forwardStiffness;

    [Header("横方向の摩擦（Sideways Friction）")]
    [SerializeField] private float _sidewaysExtremumSlip;
    [SerializeField] private float _sidewaysExtremumValue;
    [SerializeField] private float _sidewaysAsymptoteSlip;
    [SerializeField] private float _sidewaysAsymptoteValue;
    [SerializeField] private float _sidewaysStiffness;

    [Header("エンジン設定")]
    [SerializeField] private AnimationCurve _torqueCurve;
    [SerializeField] private float _idleRPM;
    [SerializeField] private float _idleThrottle;
    [SerializeField] private float _revLimitRPM;
    [SerializeField, Range(0.001f, 1f)] private float _momentOfInertia;
    [SerializeField] private float _baseInternalResistance;
    [SerializeField] private float _coefficientInternalResistance;

    [Header("ドライブトレイン設定")]
    [SerializeField] private float[] _gearsRatio;
    [SerializeField] private float _finalRatio;
    [SerializeField] private float _transmissionEfficiency;
    [SerializeField] private float _clutchCoefficient;
    [SerializeField] private float _maxClutchTorque;
    [SerializeField] private float _clutchEngageStartRPM;
    [SerializeField] private float _clutchFullEngageRPM;
    [SerializeField] private float _atShiftUpRPM;
    [SerializeField] private float _atShiftDownRPM;
    [SerializeField] private float _shiftWaitTime;

    [Header("実車諸元モード")]
    [Tooltip("オンのとき実車諸元からタイヤ半径・最大舵角・重心Z・前後サス・前後ブレーキを自動算出する")]
    [SerializeField] private bool _useRealCarSpecs = false;

    [Header("実車寸法・重量配分")]
    [Tooltip("ホイールベース(m)")]
    [Range(1.0f, 5.0f)]
    [SerializeField] private float _wheelbase = 2.340f;

    [Tooltip("フロントトレッド(m)")]
    [Range(0.8f, 2.5f)]
    [SerializeField] private float _frontTrack = 1.300f;

    [Tooltip("前軸の重量配分(比率。0.61 = 前61%:後39%)")]
    [Range(0.30f, 0.75f)]
    [SerializeField] private float _frontWeightDistribution = 0.61f;

    [Tooltip("最小回転半径(m。最外輪基準)")]
    [Range(2.5f, 10.0f)]
    [SerializeField] private float _minTurningRadius = 4.4f;

    [Header("実車タイヤ表記(例: 135/80R12)")]
    [Tooltip("タイヤ幅(mm)")]
    [Range(100f, 355f)]
    [SerializeField] private float _tireWidthMm = 135f;

    [Tooltip("扁平率(%)")]
    [Range(25f, 95f)]
    [SerializeField] private float _tireAspectRatio = 80f;

    [Tooltip("リム径(インチ)")]
    [Range(10f, 24f)]
    [SerializeField] private float _rimDiameterInch = 12f;

    [Header("実車サスペンション指標")]
    [Tooltip("前輪の固有振動数(Hz)")]
    [Range(0.6f, 4.0f)]
    [SerializeField] private float _frontRideFrequencyHz = 1.35f;

    [Tooltip("後輪の固有振動数(Hz)")]
    [Range(0.6f, 4.0f)]
    [SerializeField] private float _rearRideFrequencyHz = 1.45f;

    [Tooltip("減衰比 ζ(無次元)")]
    [Range(0.15f, 1.5f)]
    [SerializeField] private float _dampingRatio = 0.60f;

    [Header("実車ブレーキ指標")]
    [Tooltip("最大制動設計G(G)")]
    [Range(0.3f, 2.0f)]
    [SerializeField] private float _brakeMaxDecelG = 0.95f;

    [Tooltip("前輪ブレーキ配分(比率。0.70 = 前70%:後30%)")]
    [Range(0.50f, 0.90f)]
    [SerializeField] private float _frontBrakeBias = 0.70f;

    [Header("実車エンジン公称値(自動カーブ生成用)")]
    [Tooltip("実車諸元モードかつオンのとき、下の公称ピーク値からトルクカーブを自動生成する")]
    [SerializeField] private bool _autoGenerateTorqueCurve = false;

    [Tooltip("最大トルク(N·m)")]
    [Range(10f, 1500f)]
    [SerializeField] private float _peakTorqueNm = 62.0f;

    [Tooltip("最大トルク発生回転数(RPM)")]
    [Range(1000f, 12000f)]
    [SerializeField] private float _peakTorqueRPM = 4000f;

    [Tooltip("最高出力(PS)")]
    [Range(10f, 1500f)]
    [SerializeField] private float _peakPowerPs = 50.0f;

    [Tooltip("最高出力発生回転数(RPM)")]
    [Range(2000f, 15000f)]
    [SerializeField] private float _peakPowerRPM = 6500f;

    [Header("実車アンチロールバー指標")]
    [Tooltip("前輪バネ定数に対する前アンチロールバー剛性の比率(比率)")]
    [Range(0f, 1.5f)]
    [SerializeField] private float _frontAntiRollRatio = 0.35f;

    [Tooltip("後輪バネ定数に対する後アンチロールバー剛性の比率(比率)")]
    [Range(0f, 1.5f)]
    [SerializeField] private float _rearAntiRollRatio = 0.25f;

    /// <summary>Play 中の Inspector 変更を検知するための更新カウンタ</summary>
    private int _revision;

    // ===== プロパティ =====

    // 車両基礎設定
    public float Mass => _mass;
    public Vector3 CenterOfMass => _centerOfMass;
    public float MaxSteeringAngle => _maxSteeringAngle;
    public float MaxBrakeTorque => _maxBrakeTorque;
    public float MaxSideBrakeTorque => _maxSideBrakeTorque;
    public bool[] AxleMotor => _axleMotor;
    public bool[] AxleSteering => _axleSteering;

    // WheelCollider設定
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

    // 実車諸元モード
    /// <summary>実車諸元から物理値を自動算出するか</summary>
    public bool UseRealCarSpecs => _useRealCarSpecs;
    /// <summary>ホイールベース(m)</summary>
    public float Wheelbase => _wheelbase;
    /// <summary>フロントトレッド(m)</summary>
    public float FrontTrack => _frontTrack;
    /// <summary>前軸の重量配分(比率)</summary>
    public float FrontWeightDistribution => _frontWeightDistribution;
    /// <summary>最小回転半径(m)</summary>
    public float MinTurningRadius => _minTurningRadius;
    /// <summary>タイヤ幅(mm)</summary>
    public float TireWidthMm => _tireWidthMm;
    /// <summary>扁平率(%)</summary>
    public float TireAspectRatio => _tireAspectRatio;
    /// <summary>リム径(インチ)</summary>
    public float RimDiameterInch => _rimDiameterInch;
    /// <summary>前輪の固有振動数(Hz)</summary>
    public float FrontRideFrequencyHz => _frontRideFrequencyHz;
    /// <summary>後輪の固有振動数(Hz)</summary>
    public float RearRideFrequencyHz => _rearRideFrequencyHz;
    /// <summary>減衰比 ζ(無次元)</summary>
    public float DampingRatio => _dampingRatio;
    /// <summary>最大制動設計G(G)</summary>
    public float BrakeMaxDecelG => _brakeMaxDecelG;
    /// <summary>前輪ブレーキ配分(比率)</summary>
    public float FrontBrakeBias => _frontBrakeBias;
    /// <summary>公称ピーク値からトルクカーブを自動生成するか</summary>
    public bool AutoGenerateTorqueCurve => _autoGenerateTorqueCurve;
    /// <summary>最大トルク(N·m)</summary>
    public float PeakTorqueNm => _peakTorqueNm;
    /// <summary>最大トルク発生回転数(RPM)</summary>
    public float PeakTorqueRPM => _peakTorqueRPM;
    /// <summary>最高出力(PS)</summary>
    public float PeakPowerPs => _peakPowerPs;
    /// <summary>最高出力発生回転数(RPM)</summary>
    public float PeakPowerRPM => _peakPowerRPM;
    /// <summary>前輪バネ定数に対する前アンチロールバー剛性の比率(比率)</summary>
    public float FrontAntiRollRatio => _frontAntiRollRatio;
    /// <summary>後輪バネ定数に対する後アンチロールバー剛性の比率(比率)</summary>
    public float RearAntiRollRatio => _rearAntiRollRatio;
    /// <summary>Inspector の値が更新された回数を表すカウンタ</summary>
    public int Revision => _revision;

    /// <summary>
    /// Inspector 上で値が変更されたときに更新カウンタを進める。
    /// Android ビルドでも参照が崩れないよう #if UNITY_EDITOR では囲まない
    /// </summary>
    private void OnValidate()
    {
        // Play 中に CarController が変更を検知できるようカウンタを増やす
        _revision++;
    }
}
