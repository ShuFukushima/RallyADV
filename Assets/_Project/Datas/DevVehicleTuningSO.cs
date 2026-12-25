using UnityEngine;

/// <summary>
/// 開発者専用の一括微調整データを保持する ScriptableObject。
/// プレイヤーのパーツカスタム(TuningPartSO)とは分離して管理し、全車・カメラで共有して1アセットを使う
/// </summary>
[CreateAssetMenu(fileName = "DevVehicleTuning", menuName = "ScriptableObjects/DevVehicleTuning")]
public class DevVehicleTuningSO : ScriptableObject
{
    [Header("リアルタイム反映")]
    [Tooltip("Play 中の Inspector 変更を即時反映するか(オフのときは起動時の値のみ使う)")]
    [SerializeField] private bool _enableLiveUpdate = true;

    [Header("操作レスポンス(ボタン入力)")]
    [Tooltip("ハンドルを切る速さ(1秒あたりの入力量)")]
    [Range(0.1f, 15f)]
    [SerializeField] private float _steerSpeed = 2.5f;

    [Tooltip("ハンドルを離したときに戻る速さ(1秒あたりの入力量)")]
    [Range(0.1f, 20f)]
    [SerializeField] private float _steerReturnSpeed = 4.0f;

    [Tooltip("アクセル入力の立ち上がり速度(1秒あたりの入力量)")]
    [Range(0.5f, 30f)]
    [SerializeField] private float _throttleRiseSpeed = 4.0f;

    [Header("開発用の全体挙動倍率(基準=1.0)")]
    [Tooltip("全タイヤ・全路面の最終グリップ倍率(倍)")]
    [Range(0.2f, 3.0f)]
    [SerializeField] private float _globalGripMultiplier = 1.0f;

    [Tooltip("フットブレーキ全体の倍率(倍)")]
    [Range(0.2f, 3.0f)]
    [SerializeField] private float _globalBrakeMultiplier = 1.0f;

    [Tooltip("サスペンションバネ全体の倍率(倍)")]
    [Range(0.2f, 3.0f)]
    [SerializeField] private float _globalSuspensionStiffnessMultiplier = 1.0f;

    [Tooltip("サスペンションダンパー全体の倍率(倍)")]
    [Range(0.2f, 3.0f)]
    [SerializeField] private float _globalSuspensionDamperMultiplier = 1.0f;

    [Tooltip("エンジン発生トルク全体の倍率(倍)")]
    [Range(0.2f, 3.0f)]
    [SerializeField] private float _globalEngineTorqueMultiplier = 1.0f;

    [Header("開発用の変速上書き")]
    [Tooltip("オンのとき DriveTrainModel の AT/MT を下の値で上書きする")]
    [SerializeField] private bool _overrideTransmission = false;

    [Tooltip("上書きする変速方式(AT / MT)")]
    [SerializeField] private DriveTrainModel.Transmission _transmissionMode = DriveTrainModel.Transmission.AT;

    [Header("カメラ追従の一括調整")]
    [Tooltip("オンのとき VehicleFollowCamera の設定を下で上書きする")]
    [SerializeField] private bool _overrideCamera = true;

    [Tooltip("追従カメラの後方距離(m)")]
    [Range(2f, 15f)]
    [SerializeField] private float _cameraDistance = 5.5f;

    [Tooltip("追従カメラの高さ(m)")]
    [Range(0.5f, 6f)]
    [SerializeField] private float _cameraHeight = 1.7f;

    [Tooltip("追従カメラの注視点高さ(m)")]
    [Range(0f, 3f)]
    [SerializeField] private float _cameraLookHeight = 0.9f;

    [Tooltip("追従カメラの滑らかさ(秒)")]
    [Range(0.01f, 1.0f)]
    [SerializeField] private float _cameraSmoothTime = 0.12f;

    [Header("アンチロールバー(スタビライザー)")]
    [Tooltip("アンチロールバーを有効にするか")]
    [SerializeField] private bool _enableAntiRollBar = true;

    [Tooltip("アンチロールバー剛性の全体倍率(倍)")]
    [Range(0f, 3.0f)]
    [SerializeField] private float _globalAntiRollMultiplier = 1.0f;

    [Header("摩擦円(Combined Slip)")]
    [Tooltip("縦横スリップの摩擦円補正を有効にするか")]
    [SerializeField] private bool _enableFrictionCircle = true;

    [Tooltip("摩擦円補正の強さ(比率。0=補正なし、1=フル楕円補正)")]
    [Range(0f, 1.0f)]
    [SerializeField] private float _frictionCircleStrength = 0.70f;

    [Tooltip("片軸フルスリップ時でも相手軸に残す最低グリップ維持率(比率)")]
    [Range(0.1f, 1.0f)]
    [SerializeField] private float _frictionCircleMinRemain = 0.30f;

    [Header("アッカーマン舵角")]
    [Tooltip("左右前輪にアッカーマン舵角差を付けるか")]
    [SerializeField] private bool _enableAckermann = true;

    [Tooltip("アッカーマン適用率(比率。0=左右平行、1=100%アッカーマン)")]
    [Range(0f, 1.0f)]
    [SerializeField] private float _ackermannFactor = 1.0f;

    [Header("車速感応ステアリング補助")]
    [Tooltip("車速に応じて最大舵角を抑えるか")]
    [SerializeField] private bool _enableSpeedSensitiveSteer = true;

    [Tooltip("この車速以下は最大舵角を100%維持する(km/h)")]
    [Range(0f, 100f)]
    [SerializeField] private float _steerLimitStartSpeedKmh = 20f;

    [Tooltip("この車速以上で最小舵角率に到達する(km/h)")]
    [Range(20f, 250f)]
    [SerializeField] private float _steerLimitMaxSpeedKmh = 100f;

    [Tooltip("高速時の最大舵角率(比率。例: 0.25で25%)")]
    [Range(0.05f, 1.0f)]
    [SerializeField] private float _highSpeedSteerRatio = 0.25f;

    /// <summary>Play 中の Inspector 変更を検知するための更新カウンタ</summary>
    private int _revision;

    // ===== プロパティ =====

    /// <summary>Play 中の Inspector 変更を即時反映するか</summary>
    public bool EnableLiveUpdate => _enableLiveUpdate;

    /// <summary>ハンドルを切る速さ(1秒あたりの入力量)</summary>
    public float SteerSpeed => _steerSpeed;

    /// <summary>ハンドルを離したときに戻る速さ(1秒あたりの入力量)</summary>
    public float SteerReturnSpeed => _steerReturnSpeed;

    /// <summary>アクセル入力の立ち上がり速度(1秒あたりの入力量)</summary>
    public float ThrottleRiseSpeed => _throttleRiseSpeed;

    /// <summary>全タイヤ・全路面の最終グリップ倍率(倍)</summary>
    public float GlobalGripMultiplier => _globalGripMultiplier;

    /// <summary>フットブレーキ全体の倍率(倍)</summary>
    public float GlobalBrakeMultiplier => _globalBrakeMultiplier;

    /// <summary>サスペンションバネ全体の倍率(倍)</summary>
    public float GlobalSuspensionStiffnessMultiplier => _globalSuspensionStiffnessMultiplier;

    /// <summary>サスペンションダンパー全体の倍率(倍)</summary>
    public float GlobalSuspensionDamperMultiplier => _globalSuspensionDamperMultiplier;

    /// <summary>エンジン発生トルク全体の倍率(倍)</summary>
    public float GlobalEngineTorqueMultiplier => _globalEngineTorqueMultiplier;

    /// <summary>DriveTrainModel の変速方式を上書きするか</summary>
    public bool OverrideTransmission => _overrideTransmission;

    /// <summary>上書きする変速方式(AT / MT)</summary>
    public DriveTrainModel.Transmission TransmissionMode => _transmissionMode;

    /// <summary>VehicleFollowCamera の設定を上書きするか</summary>
    public bool OverrideCamera => _overrideCamera;

    /// <summary>追従カメラの後方距離(m)</summary>
    public float CameraDistance => _cameraDistance;

    /// <summary>追従カメラの高さ(m)</summary>
    public float CameraHeight => _cameraHeight;

    /// <summary>追従カメラの注視点高さ(m)</summary>
    public float CameraLookHeight => _cameraLookHeight;

    /// <summary>追従カメラの滑らかさ(秒)</summary>
    public float CameraSmoothTime => _cameraSmoothTime;

    /// <summary>アンチロールバーを有効にするか</summary>
    public bool EnableAntiRollBar => _enableAntiRollBar;

    /// <summary>アンチロールバー剛性の全体倍率(倍)</summary>
    public float GlobalAntiRollMultiplier => _globalAntiRollMultiplier;

    /// <summary>縦横スリップの摩擦円補正を有効にするか</summary>
    public bool EnableFrictionCircle => _enableFrictionCircle;

    /// <summary>摩擦円補正の強さ(比率。0=補正なし、1=フル楕円補正)</summary>
    public float FrictionCircleStrength => _frictionCircleStrength;

    /// <summary>片軸フルスリップ時でも相手軸に残す最低グリップ維持率(比率)</summary>
    public float FrictionCircleMinRemain => _frictionCircleMinRemain;

    /// <summary>左右前輪にアッカーマン舵角差を付けるか</summary>
    public bool EnableAckermann => _enableAckermann;

    /// <summary>アッカーマン適用率(比率。0=左右平行、1=100%アッカーマン)</summary>
    public float AckermannFactor => _ackermannFactor;

    /// <summary>車速に応じて最大舵角を抑えるか</summary>
    public bool EnableSpeedSensitiveSteer => _enableSpeedSensitiveSteer;

    /// <summary>この車速以下は最大舵角を100%維持する(km/h)</summary>
    public float SteerLimitStartSpeedKmh => _steerLimitStartSpeedKmh;

    /// <summary>この車速以上で最小舵角率に到達する(km/h)</summary>
    public float SteerLimitMaxSpeedKmh => _steerLimitMaxSpeedKmh;

    /// <summary>高速時の最大舵角率(比率)</summary>
    public float HighSpeedSteerRatio => _highSpeedSteerRatio;

    /// <summary>Inspector の値が更新された回数を表すカウンタ</summary>
    public int Revision => _revision;

    /// <summary>
    /// Inspector 上で値が変更されたときに更新カウンタを進める。
    /// Android ビルドでも参照が崩れないよう #if UNITY_EDITOR では囲まない
    /// </summary>
    private void OnValidate()
    {
        // Play 中に各コンポーネントが変更を検知できるようカウンタを増やす
        _revision++;
    }
}
