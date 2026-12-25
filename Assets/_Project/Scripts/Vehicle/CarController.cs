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
    [Tooltip("ハンドルを離したときに戻る速度(1秒あたりの入力量、DevVehicleTuningSO 未設定時用)")]
    [SerializeField] private float _steerReturnSpeed = 4.0f;
    [Tooltip("スロットルの立ち上がり速度(1秒あたりの入力量、DevVehicleTuningSO 未設定時用)")]
    [SerializeField] private float _throttleRiseSpeed = 4.0f;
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
    [Tooltip("開発用一括調整アセット（未設定なら従来どおり動作）")]
    [SerializeField] private DevVehicleTuningSO _devTuning;
    private VehicleInput _input;

    /// <summary>前輪1輪あたりの最大フットブレーキトルク（N·m）</summary>
    private float _frontMaxBrakeTorque;
    /// <summary>後輪1輪あたりの最大フットブレーキトルク（N·m）</summary>
    private float _rearMaxBrakeTorque;
    /// <summary>現在適用中のステアリング操作速度（1/秒）</summary>
    private float _activeSteerSpeed;
    /// <summary>現在適用中のステアリング戻り速度（1/秒）</summary>
    private float _activeSteerReturnSpeed;
    /// <summary>現在適用中のスロットル立ち上がり速度（1/秒）</summary>
    private float _activeThrottleRiseSpeed;
    /// <summary>前回適用した VehicleSettingSO の更新カウンタ</summary>
    private int _lastSettingRevision = -1;
    /// <summary>前回適用した DevVehicleTuningSO の更新カウンタ</summary>
    private int _lastDevTuningRevision = -1;

    [Header("表示用")]
    [Tooltip("前輪1輪あたりの最大フットブレーキトルク（N·m）。Play 中の確認用で、入力しない")]
    [SerializeField] private float _displayFrontMaxBrakeTorque;
    [Tooltip("後輪1輪あたりの最大フットブレーキトルク（N·m）。Play 中の確認用で、入力しない")]
    [SerializeField] private float _displayRearMaxBrakeTorque;

    /// <summary>
    /// 必須参照をまとめて確認し、実行時設定を各部品へ反映する。Unity の起動時に自動実行される
    /// </summary>
    private void Awake()
    {
        // GetComponent で取得する参照は途中の return より先にまとめて取得する
        _rb = GetComponent<Rigidbody>();
        _input = GetComponent<VehicleInput>();

        // 参照の付け忘れを Awake で1回だけまとめてチェックし、Play 中のログ連発を防ぐ
        if (_rb == null)
        {
            Debug.LogError("CarControllerにRigidbodyが設定されていません");
        }
        if (_driveTrain == null)
        {
            Debug.LogError("CarControllerにDriveTrainModelが設定されていません");
        }
        if (_input == null)
        {
            Debug.LogError("VehicleInputを設定してください。");
        }
        if (_gripController == null)
        {
            Debug.LogError("CarControllerにGripControllerが設定されていません");
        }
        if (_tuningController == null)
        {
            Debug.LogError("CarControllerにVehicleTuningControllerが設定されていません");
        }
        if (_setting == null)
        {
            Debug.LogError("CarControllerにVehicle Setting SOが設定されていません！");
            return;
        }

        // 初回の車両設定を全コンポーネントへ反映し、変更検知用の更新カウンタを記録する
        ApplyVehicleSettings();
        _lastSettingRevision = _setting.Revision;
        _lastDevTuningRevision = _devTuning != null ? _devTuning.Revision : -1;
    }

    /// <summary>
    /// 車両設定と開発用一括調整を組み立てて、Rigidbody・WheelCollider・駆動系・グリップへ反映する。
    /// Awake と Update（リアルタイム反映時）から呼び出す
    /// </summary>
    private void ApplyVehicleSettings()
    {
        if (_setting == null)
        {
            return;
        }

        // チューニング制御から実行時性能を組み立てる（未割り当て時は基準設定と開発用倍率のみで組み立てる）
        VehicleRuntimeSetting runtimeSetting;
        if (_tuningController != null)
        {
            runtimeSetting = _tuningController.BuildRuntimeSetting(_setting, _devTuning);
        }
        else
        {
            runtimeSetting = new VehicleRuntimeSetting(_setting);
            runtimeSetting.ApplyDevTuning(_devTuning);
        }

        if (runtimeSetting == null)
        {
            return;
        }

        // Rigidbody へ質量と重心を反映する
        if (_rb != null)
        {
            _rb.mass = runtimeSetting.Mass;
            _rb.centerOfMass = runtimeSetting.CenterOfMass;
        }

        // 舵角と前後ブレーキトルクをキャッシュし、表示用フィールドへ反映する
        _maxSteeringAngle = runtimeSetting.MaxSteeringAngle;
        _frontMaxBrakeTorque = runtimeSetting.FrontMaxBrakeTorque;
        _rearMaxBrakeTorque = runtimeSetting.RearMaxBrakeTorque;
        _maxBrakeTorque = _frontMaxBrakeTorque;
        _maxSideBrakeTorque = runtimeSetting.MaxSideBrakeTorque;
        _displayFrontMaxBrakeTorque = _frontMaxBrakeTorque;
        _displayRearMaxBrakeTorque = _rearMaxBrakeTorque;

        // 操作レスポンスをキャッシュする（リアルタイム反映オフ時は起動時の値が維持される）
        _activeSteerSpeed = _devTuning != null ? _devTuning.SteerSpeed : _steerSpeed;
        _activeSteerReturnSpeed = _devTuning != null ? _devTuning.SteerReturnSpeed : _steerReturnSpeed;
        _activeThrottleRiseSpeed = _devTuning != null ? _devTuning.ThrottleRiseSpeed : _throttleRiseSpeed;

        // 前輪用・後輪用のサスペンション設定と摩擦カーブを組み立てる
        JointSpring frontSuspensionSpring = new JointSpring();
        frontSuspensionSpring.spring = runtimeSetting.FrontSpring;
        frontSuspensionSpring.damper = runtimeSetting.FrontDamper;
        frontSuspensionSpring.targetPosition = runtimeSetting.TargetPosition;

        JointSpring rearSuspensionSpring = new JointSpring();
        rearSuspensionSpring.spring = runtimeSetting.RearSpring;
        rearSuspensionSpring.damper = runtimeSetting.RearDamper;
        rearSuspensionSpring.targetPosition = runtimeSetting.TargetPosition;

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

        // 各車軸の駆動・操舵フラグと前後別 WheelCollider 設定を安全に反映する
        if (_axleInfos != null)
        {
            for (int i = 0; i < _axleInfos.Count; i++)
            {
                AxleInfo axleInfo = _axleInfos[i];
                if (axleInfo == null)
                {
                    continue;
                }

                // 配列長が足りない場合でも範囲外例外を出さないよう確認してから写す
                if (runtimeSetting.AxleMotor != null && i < runtimeSetting.AxleMotor.Length)
                {
                    axleInfo.motor = runtimeSetting.AxleMotor[i];
                }
                if (runtimeSetting.AxleSteering != null && i < runtimeSetting.AxleSteering.Length)
                {
                    axleInfo.steering = runtimeSetting.AxleSteering[i];
                }

                // 後輪フラグに応じて前輪用・後輪用のサスペンション設定を選ぶ
                JointSpring suspensionSpring = axleInfo.rearWheel ? rearSuspensionSpring : frontSuspensionSpring;
                ApplyWheelSettings(axleInfo.leftWheel, runtimeSetting, suspensionSpring, forwardFriction, sidewaysFriction);
                ApplyWheelSettings(axleInfo.rightWheel, runtimeSetting, suspensionSpring, forwardFriction, sidewaysFriction);
            }
        }

        // DriveTrainModel へ実行時設定と開発用の変速上書き設定を渡す
        if (_driveTrain != null)
        {
            _driveTrain.SetSetting(runtimeSetting);
            if (_devTuning != null && _devTuning.OverrideTransmission)
            {
                _driveTrain.SetTransmission(_devTuning.TransmissionMode);
            }
            else
            {
                _driveTrain.ResetTransmissionToDefault();
            }
        }

        // GripController へ実行時設定・開発用全体グリップ倍率・選択タイヤを渡す
        if (_gripController != null)
        {
            _gripController.SetSetting(runtimeSetting);
            _gripController.SetGlobalGripMultiplier(_devTuning != null ? _devTuning.GlobalGripMultiplier : 1.0f);

            // タイヤ枠のパーツが選ばれていれば、基準タイヤを差し替える
            if (_tuningController != null && _tuningController.SelectedTire != null)
            {
                _gripController.SetTire(_tuningController.SelectedTire);
            }
        }
    }

    /// <summary>
    /// 1輪分の WheelCollider に半径・減衰・サスペンション・摩擦カーブを反映する。ApplyVehicleSettings から呼び出す
    /// </summary>
    /// <param name="wheel">設定対象の WheelCollider（null なら何もしない）</param>
    /// <param name="runtimeSetting">反映元の実行時車両設定</param>
    /// <param name="suspensionSpring">前後別に選択済みのサスペンション設定</param>
    /// <param name="forwardFriction">前後方向の摩擦カーブ</param>
    /// <param name="sidewaysFriction">横方向の摩擦カーブ</param>
    private void ApplyWheelSettings(
        WheelCollider wheel,
        VehicleRuntimeSetting runtimeSetting,
        JointSpring suspensionSpring,
        WheelFrictionCurve forwardFriction,
        WheelFrictionCurve sidewaysFriction)
    {
        if (wheel == null)
        {
            return;
        }

        // 高速域（5 m/s = 18 km/h 以上）で WheelCollider のサブステップが 1 に落ちて車輪回転が発振するのを防ぐ
        wheel.ConfigureVehicleSubsteps(5f, 12, 15);

        wheel.radius = runtimeSetting.WheelRadius;
        wheel.wheelDampingRate = runtimeSetting.WheelDampingRate;
        wheel.suspensionDistance = runtimeSetting.SuspensionDistance;
        wheel.suspensionSpring = suspensionSpring;
        wheel.forwardFriction = forwardFriction;
        wheel.sidewaysFriction = sidewaysFriction;
    }

    /// <summary>
    /// 4輪の WheelCollider 参照を配列へキャッシュする。Unity の開始時に自動実行される
    /// </summary>
    private void Start()
    {
        // 車軸が2つ揃っているときだけ4輪配列へ詰める
        if (_axleInfos != null && _axleInfos.Count >= 2 && _axleInfos[0] != null && _axleInfos[1] != null)
        {
            _wheels[0] = _axleInfos[0].leftWheel;
            _wheels[1] = _axleInfos[0].rightWheel;
            _wheels[2] = _axleInfos[1].leftWheel;
            _wheels[3] = _axleInfos[1].rightWheel;
        }
    }

    /// <summary>
    /// リアルタイム設定変更の検知・プレイヤー入力の更新・車速算出を行う。Unity から毎フレーム呼ばれる
    /// </summary>
    private void Update()
    {
        // 開発用リアルタイム反映がオンでアセットの値が更新されたら即時再適用する
        if (_setting != null && _devTuning != null && _devTuning.EnableLiveUpdate)
        {
            if (_setting.Revision != _lastSettingRevision || _devTuning.Revision != _lastDevTuningRevision)
            {
                ApplyVehicleSettings();
                _lastSettingRevision = _setting.Revision;
                _lastDevTuningRevision = _devTuning.Revision;
            }
        }

        // 入力コンポーネントがある場合のみスロットル・ステア・ブレーキ・変速を更新する
        if (_input != null)
        {
            // スロットル
            if (_input.Throttle > 0)
            {
                _throttleInput += _activeThrottleRiseSpeed * Time.deltaTime;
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
            if (_input.Steer > 0)
            {
                _steeringInput += _activeSteerSpeed * Time.deltaTime;
            }
            else if (_input.Steer < 0)
            {
                _steeringInput -= _activeSteerSpeed * Time.deltaTime;
            }
            else
            {
                // 入力を離したら戻り速度で中央へ戻す
                _steeringInput = Mathf.MoveTowards(_steeringInput, 0f, _activeSteerReturnSpeed * Time.deltaTime);
            }
            _steeringInput = Mathf.Clamp(_steeringInput, -1f, 1f);

            // ブレーキ
            _brakeInput = _input.Brake;

            // サイドブレーキ
            _sideBrakeInput = _input.SideBrake ? 1f : 0f;

            // 変速処理（DriveTrainModel 未設定時の例外を避ける）
            if (_driveTrain != null)
            {
                if (_input.ShiftUpPressed)
                {
                    _driveTrain.ShiftUp();
                }
                if (_input.ShiftDownPressed)
                {
                    _driveTrain.ShiftDown();
                }
            }
        }

        // 速度取得（入力未設定でも車速表示が止まらないように常に更新する）
        if (_rb != null)
        {
            _speedKmh = _rb.linearVelocity.magnitude * 3.6f;
        }
    }

    /// <summary>
    /// 駆動トルク算出と各車輪への操舵・駆動・前後別ブレーキ・グリップ更新を行う。Unity から固定間隔で呼ばれる
    /// </summary>
    private void FixedUpdate()
    {
        // 必須設定や車軸情報が揃っていなければ物理処理を止める
        if (_setting == null || _driveTrain == null || _axleInfos == null || _axleInfos.Count == 0)
        {
            return;
        }

        // まず駆動輪かどうかを確認し、駆動輪の平均回転数を求める
        _driveWheelRPMAve = 0f;
        _driveWheelCount = 0;
        foreach (AxleInfo axleInfo in _axleInfos)
        {
            if (axleInfo == null || !axleInfo.motor)
            {
                continue;
            }

            if (axleInfo.leftWheel != null)
            {
                _driveWheelRPMAve += axleInfo.leftWheel.rpm;
                _driveWheelCount++;
            }
            if (axleInfo.rightWheel != null)
            {
                _driveWheelRPMAve += axleInfo.rightWheel.rpm;
                _driveWheelCount++;
            }
        }

        // 駆動輪が1輪もない場合は 0 除算を防ぐためここで処理を終了する
        if (_driveWheelCount == 0)
        {
            return;
        }

        // 駆動輪の平均回転数を算出
        _driveWheelRPMAve = _driveWheelRPMAve / (float)_driveWheelCount;

        // 車体の前進方向の速度(m/s)を求める（後進や空転の影響を除いた AT 変速判定用）
        float forwardSpeedMs = _rb != null ? Mathf.Max(0f, Vector3.Dot(_rb.linearVelocity, transform.forward)) : 0f;

        // 駆動輪の総トルクを算出（ドライブトレイン→エンジン）
        float allWheelTorque = _driveTrain.DriveTrainStep(_driveWheelRPMAve, _throttleInput, forwardSpeedMs);

        // 駆動輪1つのトルクは総トルク÷駆動輪数、フットブレーキは前後別に計算する
        float motor = allWheelTorque / (float)_driveWheelCount;
        float steering = _maxSteeringAngle * _steeringInput;
        float frontBrake = _frontMaxBrakeTorque * _brakeInput;
        float rearBrake = _rearMaxBrakeTorque * _brakeInput;
        float sideBrake = _maxSideBrakeTorque * _sideBrakeInput;

        // トルク・ステアリング・前後別ブレーキを各車輪へ適用する
        foreach (AxleInfo axleInfo in _axleInfos)
        {
            if (axleInfo == null)
            {
                continue;
            }

            if (axleInfo.steering)
            {
                if (axleInfo.leftWheel != null)
                {
                    axleInfo.leftWheel.steerAngle = steering;
                }
                if (axleInfo.rightWheel != null)
                {
                    axleInfo.rightWheel.steerAngle = steering;
                }
            }
            if (axleInfo.motor)
            {
                if (axleInfo.leftWheel != null)
                {
                    axleInfo.leftWheel.motorTorque = motor;
                }
                if (axleInfo.rightWheel != null)
                {
                    axleInfo.rightWheel.motorTorque = motor;
                }
            }

            // 後輪は後輪ブレーキにサイドブレーキを加え、前輪は前輪ブレーキのみを適用する
            float appliedBrake = axleInfo.rearWheel ? rearBrake + sideBrake : frontBrake;
            if (axleInfo.leftWheel != null)
            {
                axleInfo.leftWheel.brakeTorque = appliedBrake;
            }
            if (axleInfo.rightWheel != null)
            {
                axleInfo.rightWheel.brakeTorque = appliedBrake;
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
