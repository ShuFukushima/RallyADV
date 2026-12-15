using System.Collections.Generic;
using UnityEngine;

public class CarController : MonoBehaviour
{
    /// <summary>個々の車軸の情報（左右駆動輪・ハンドル）</summary>
    [SerializeField] private List<AxleInfo> _axleInfos;
    /// <summary>最大舵角</summary>
    [SerializeField] private float _maxSteeringAngle; // 適用可能な最大ハンドル角度
    /// <summary>ステアリングを回す速度</summary>
    [SerializeField] private float _steerSpeed = 1.0f;
    [SerializeField] private float _maxSideBrakeTorque;    // サイドブレーキの値
    [SerializeField] private float _maxBrakeTorque;
    [SerializeField] private float _throttleInput;
    [SerializeField] private float _steeringInput;
    [SerializeField] private float _brakeInput;
    [SerializeField] private float _sideBrakeInput;

    /// <summary>駆動輪の平均回転数</summary>
    [SerializeField] private float _driveWheelRPMAve = 0;
    [SerializeField] private int _driveWheelCount = 0;

    [SerializeField] private Rigidbody _rb;

    [SerializeField] private float _speedKmh = 0;
    private WheelCollider[] _wheels = new WheelCollider[4];

    [Header("プロパティ")]
    /// <summary>速度のプロパティ</summary>
    public float SpeedKmh => _speedKmh;

    [Header("参照")]
    ///<summary>実際に車輪を駆動させるトルクを求める</summary>
    [SerializeField] private DriveTrainModel _driveTrain;
    /// <summary>タイヤと路面から各輪のグリップを更新するコンポーネント</summary>
    [Tooltip("タイヤと路面から各輪のグリップを更新するコンポーネント")]
    [SerializeField] private GripController _gripController;
    /// <summary>装着パーツから現在性能を組み立てるコンポーネント</summary>
    [Tooltip("装着パーツから現在性能を組み立てるコンポーネント")]
    [SerializeField] private VehicleTuningController _tuningController;
    /// <summary>車両個別の設定</summary>
    [SerializeField] private VehicleSettingSO _setting = null;
    private VehicleInput _input;

    private void Awake()
    {
        // GetComponent で取得する参照は途中の return より先にまとめて取得する
        _rb = GetComponent<Rigidbody>();
        _input = GetComponent<VehicleInput>();

        // 設定を写す
        if (_setting == null)
        {
            Debug.LogError("CarControllerにVehicle Setting SOが設定されていません！");
            return;
        }

        // チューニング制御から実行時性能を組み立てる（未割り当てでも基準値のまま初期化を続ける）
        VehicleRuntimeSetting runtimeSetting;
        if (_tuningController != null)
        {
            runtimeSetting = _tuningController.BuildRuntimeSetting(_setting);
        }
        else
        {
            Debug.LogError("CarControllerにVehicleTuningControllerが設定されていません");
            runtimeSetting = new VehicleRuntimeSetting(_setting);
        }

        // Rigidbody
        _rb.mass = runtimeSetting.Mass;
        _rb.centerOfMass = runtimeSetting.CenterOfMass;

        // CarController
        _maxSteeringAngle = runtimeSetting.MaxSteeringAngle;
        _maxBrakeTorque = runtimeSetting.MaxBrakeTorque;
        _maxSideBrakeTorque = runtimeSetting.MaxSideBrakeTorque;
        _axleInfos[0].motor = runtimeSetting.AxleMotor[0];
        _axleInfos[1].motor = runtimeSetting.AxleMotor[1];
        _axleInfos[0].steering = runtimeSetting.AxleSteering[0];
        _axleInfos[1].steering = runtimeSetting.AxleSteering[1];

        // WheelCollider の箱を先に組み立てる
        JointSpring suspensionSpring = new JointSpring();
        suspensionSpring.spring = runtimeSetting.Spring;
        suspensionSpring.damper = runtimeSetting.Damper;
        suspensionSpring.targetPosition = runtimeSetting.TargetPosition;

        WheelFrictionCurve forwardFriction = new WheelFrictionCurve();
        forwardFriction.extremumSlip = runtimeSetting.ForwardExtremumSlip;
        forwardFriction.extremumValue = runtimeSetting.ForwardExtremumValue;
        forwardFriction.asymptoteSlip = runtimeSetting.ForwardAsymptoteSlip;
        forwardFriction.asymptoteValue = runtimeSetting.ForwardAsymptoteValue;
        forwardFriction.stiffness = runtimeSetting.ForwardStiffness;

        WheelFrictionCurve sidewaysFriction = new WheelFrictionCurve();
        sidewaysFriction.extremumSlip = runtimeSetting.SidewaysExtremumSlip;
        sidewaysFriction.extremumValue = runtimeSetting.SidewaysExtremumValue;
        sidewaysFriction.asymptoteSlip = runtimeSetting.SidewaysAsymptoteSlip;
        sidewaysFriction.asymptoteValue = runtimeSetting.SidewaysAsymptoteValue;
        sidewaysFriction.stiffness = runtimeSetting.SidewaysStiffness;

        // WheelCollider
        foreach (AxleInfo axleInfo in _axleInfos)
        {
            WheelCollider[] wheels = { axleInfo.leftWheel, axleInfo.rightWheel };
            foreach (WheelCollider wheel in wheels)
            {
                wheel.radius = runtimeSetting.WheelRadius;
                wheel.wheelDampingRate = runtimeSetting.WheelDampingRate;
                wheel.suspensionDistance = runtimeSetting.SuspensionDistance;
                wheel.suspensionSpring = suspensionSpring;
                wheel.forwardFriction = forwardFriction;
                wheel.sidewaysFriction = sidewaysFriction;
            }

        }

        // DriveTrainModelに実行時設定を渡す
        _driveTrain.SetSetting(runtimeSetting);

        // つけ忘れ防止
        if (_input == null)
        {
            Debug.LogError("VehicleInputを設定してください。");
            return;
        }

        // GripControllerの付け忘れを確認し、実行時設定と選択タイヤを渡す
        if (_gripController == null)
        {
            Debug.LogError("CarControllerにGripControllerが設定されていません");
            return;
        }
        _gripController.SetSetting(runtimeSetting);

        // タイヤ枠のパーツが選ばれていれば、基準タイヤを差し替える
        if (_tuningController != null && _tuningController.SelectedTire != null)
        {
            _gripController.SetTire(_tuningController.SelectedTire);
        }

    }

    private void Start()
    {

        // 情報を各輪ごとに読み取る
        _wheels[0] = _axleInfos[0].leftWheel;
        _wheels[1] = _axleInfos[0].rightWheel;
        _wheels[2] = _axleInfos[1].leftWheel;
        _wheels[3] = _axleInfos[1].rightWheel;
        
    }

    private void Update()
    {
        // スロットル
        if (_input.Throttle > 0)
        {
            _throttleInput += 1f * Time.deltaTime;
        }
        else
        {
            _throttleInput = 0f;
        }
        if (_throttleInput >= 1.0f)
        {
            _throttleInput = 1.0f;
        }

        // ステアリング
        if(_input.Steer > 0)
        {
            _steeringInput += _steerSpeed * Time.deltaTime;
        }
        else if(_input.Steer < 0)
        {
            _steeringInput -= _steerSpeed * Time.deltaTime;
        }
        else
        {
            // 少しずつ減らす
            _steeringInput = Mathf.MoveTowards(_steeringInput, 0f, _steerSpeed * Time.deltaTime);
        }
        _steeringInput = Mathf.Clamp(_steeringInput, -1f, 1f);
        
        // ブレーキ
        _brakeInput = _input.Brake;

        // サイドブレーキ
        _sideBrakeInput = _input.SideBrake ? 1f : 0f;

        // 変速処理
        if (_input.ShiftUpPressed)
        {
            _driveTrain.ShiftUp();
        }
        if(_input.ShiftDownPressed)
        {
            _driveTrain.ShiftDown();
        }

        // 速度取得
        _speedKmh = _rb.linearVelocity.magnitude * 3.6f;
    }

    private void FixedUpdate()
    {


        // まず駆動輪かどうか、駆動輪の回転平均を求め、ドライブトレインから車輪側のトルクを算出する
        _driveWheelRPMAve = 0f;
        _driveWheelCount = 0;
        foreach (AxleInfo axleInfo in _axleInfos)
        {
            if (axleInfo.motor)
            {
                _driveWheelRPMAve += axleInfo.leftWheel.rpm;
                _driveWheelRPMAve += axleInfo.rightWheel.rpm;

                _driveWheelCount += 2;
            }

        }

        // 駆動輪の平均回転数を算出
        _driveWheelRPMAve = _driveWheelRPMAve / (float)_driveWheelCount;

        // 車体の前進方向の速度(m/s)を求める（後進や空転の影響を除いた AT 変速判定用）
        float forwardSpeedMs = _rb != null ? Mathf.Max(0f, Vector3.Dot(_rb.linearVelocity, transform.forward)) : 0f;

        // 駆動輪の総トルクを算出（ドライブトレイン→エンジン）
        float allWheelTorque = _driveTrain.DriveTrainStep(_driveWheelRPMAve, _throttleInput, forwardSpeedMs);

        // 駆動輪1つのトルクは総トルク÷駆動輪数
        float motor = allWheelTorque / (float)_driveWheelCount;
        float steering = _maxSteeringAngle * _steeringInput;
        float brake = _maxBrakeTorque * _brakeInput;
        float sideBrake = _maxSideBrakeTorque * _sideBrakeInput;

        // トルク・ステアリング・ブレーキを適用する
        foreach (AxleInfo axleInfo in _axleInfos)
        {
            if (axleInfo.steering)
            {
                axleInfo.leftWheel.steerAngle = steering;
                axleInfo.rightWheel.steerAngle = steering;
            }
            if (axleInfo.motor)
            {
                axleInfo.leftWheel.motorTorque = motor;
                axleInfo.rightWheel.motorTorque = motor;
            }

            if(axleInfo.rearWheel)
            {
                // 後輪ならサイドブレーキのトルクを加える（押してなければ0）
                axleInfo.leftWheel.brakeTorque = brake + sideBrake;
                axleInfo.rightWheel.brakeTorque = brake + sideBrake;
            }
            else
            {
                axleInfo.leftWheel.brakeTorque = brake;
                axleInfo.rightWheel.brakeTorque = brake;
            }
        }

        // トルク・ステアリング・ブレーキを入れたあとに、路面とタイヤに応じた各輪のグリップを更新する
        if (_gripController != null)
        {
            _gripController.GripStep(_wheels);
        }
    }

    /// <summary>
    /// 指定した車輪が接地しているかを返す
    /// </summary>
    /// <param name="index"></param>
    public bool IsWheelGrounded(int index)
    {
        return _wheels[index].isGrounded;
    }

    /// <summary>
    /// 指定した車輪の前後スリップ
    /// </summary>
    /// <param name="index"></param>
    public float GetForwardSlip(int index)
    {
        // 接地情報を格納する構造体
        WheelHit hit;

        // ホイールが地面に接地している場合のみスリップ値を取得
        if (_wheels[index].GetGroundHit(out hit))
        {
            // 縦スリップ
            return hit.forwardSlip;

        }
        else
        {
            return 0f;
        }
    }

    /// <summary>
    /// 指定した車輪の左右スリップ
    /// </summary>
    /// <param name="index"></param>
    public float GetSidewaysSlip(int index)
    {
        // 接地情報を格納する構造体
        WheelHit hit;

        // ホイールが地面に接地している場合のみスリップ値を取得
        if (_wheels[index].GetGroundHit(out hit))
        {
            // 横スリップ
            return hit.sidewaysSlip;

        }
        else
        {
            return 0f;
        }
    }

    /// <summary>
    /// 指定した車輪がどのタグの地面に接地しているか
    /// </summary>
    /// <param name="index"></param>
    /// <returns></returns>
    public string GetGroundHit(int index)
    {
        // 接地情報を格納する構造体
        WheelHit hit;

        // ホイールが地面に接地している場合のみ取得
        if (_wheels[index].GetGroundHit(out hit))
        {
            return hit.collider.gameObject.tag;

        }
        else
        {
            return "no hit";
        }
    }
}
