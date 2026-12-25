using UnityEngine;

// クラッチ・ギア・ファイナル・タイヤの回転までを表すモデル
public class DriveTrainModel : MonoBehaviour
{
    /// <summary>
    /// トランスミッションの種類。
    /// Unity は列挙型を整数番号でアセットに保存するため、既存項目の番号は変更せず、追加は必ず末尾に行う
    /// </summary>
    [Tooltip("トランスミッションの種類（AT・MT）")]
    public enum Transmission
    {
        AT = 0,
        MT = 1
    }

    [Tooltip("車輪の回転数（CarControllerから取得）")]
    [SerializeField] private float _wheelRPM;
    [Tooltip("ギアを格納する配列（0が後進、1～が前進用）")]
    [SerializeField] private float[] _gearsRatio;
    [Tooltip("現在のギア")]
    [SerializeField] private int _nowGear;
    [Tooltip("ファイナル比")]
    [SerializeField] private float _finalRatio;
    [Tooltip("車輪半径（m）")]
    [SerializeField] private float _wheelRadius = 0.273f;
    [Tooltip("車輪の回転数から逆算される、エンジン側相当のRPM（テスト・表示用）")]
    [SerializeField] private float _engineRPMFromWheel;
    [Tooltip("車体の前進速度から逆算される、エンジン側相当のRPM（AT変速判定・表示用）")]
    [SerializeField] private float _engineRPMFromSpeed;
    [Tooltip("動力の伝達効率（0～1）")]
    [SerializeField, Range(0f, 1f)] private float _transmissionEfficiency = 1f;
    [Tooltip("車輪側トルク（表示用）")]
    [SerializeField] private float _wheelTorque;
    [Tooltip("エンジンRPM（実際のエンジンから読んだ値を表示）")]
    [SerializeField] private float _engineRPM;
    [Tooltip("クラッチの接続率（0で切断、1で完全につながる）")]
    [SerializeField, Range(0f, 1f)] private float _clutchConnectRate = 0f;
    [Tooltip("クラッチの係数（N・m/RPM）")]
    [SerializeField] private float _clutchCoefficient = 0.05f;
    [Tooltip("最大クラッチトルク（N・m 仮で100）")]
    [SerializeField] private float _maxClutchTorque = 100f;
    [Tooltip("回転差（表示用）")]
    [SerializeField] private float _rotateDiff;
    [Tooltip("クラッチトルク（表示用 プラスならエンジンが車輪を押し、マイナスなら車輪がエンジンを回す）")]
    [SerializeField] private float _currentClutchTorque;
    [Tooltip("クラッチ接続時のエンジンRPM")]
    [SerializeField] private float _clutchEngageStartRPM = 900f;
    [Tooltip("クラッチフル接続のエンジンRPM")]
    [SerializeField] private float _clutchFullEngageRPM = 5000f;
    [Tooltip("ATシフトアップ時の回転数")]
    [SerializeField] private float _atShiftUpRPM = 6000f;
    [Tooltip("ATシフトダウン時の回転数")]
    [SerializeField] private float _atShiftDownRPM = 2500f;
    [Tooltip("シフトチェンジ直後の待ち時間")]
    [SerializeField] private float _shiftWaitTime = 0.5f;
    [Tooltip("前のシフト操作から経った時間")]
    [SerializeField] private float _onShiftTime = 0.5f;
    [Tooltip("トランスミッションの種類（AT・MT）")]
    [SerializeField] private Transmission _transmission = Transmission.AT;

    [Header("プロパティ")]
    public int CurrentGear => _nowGear;

    [Header("参照")]
    [SerializeField] private EngineModel _engine;
    private VehicleRuntimeSetting _setting;
    /// <summary>初期設定として保持する変速方式</summary>
    private Transmission _defaultTransmission;
    /// <summary>初期変速方式をすでに保存したか</summary>
    private bool _hasDefaultTransmission;

    /// <summary>
    /// 必須参照の設定漏れを確認し、初期変速方式を保存する。Unity の起動時に自動実行される
    /// </summary>
    private void Awake()
    {
        // CarController.Awake より先に走っても後から走っても、元の変速方式を1回だけ保存する
        CaptureDefaultTransmissionIfNeeded();

        // エンジンモデルの参照が未設定ならエラーを出す（途中 return は置かない）
        if (_engine == null)
        {
            Debug.LogError("DriveTrainModelにEngineModelが設定されていません");
        }
    }

    /// <summary>
    /// ドライブトレインの1フレームのモデル 順番を明確化するため、CarController から呼び出す
    /// </summary>
    /// <param name="loadWheelRPM">CarController から受け取る駆動輪の平均回転数(RPM)</param>
    /// <param name="throttleInput">スロットル開度(0〜1)</param>
    /// <param name="vehicleSpeedMs">CarController から受け取る車体の前進速度(m/s)</param>
    /// <returns>駆動輪へ伝える総トルク(N·m)。参照未設定やギア配列が空の場合は 0</returns>
    public float DriveTrainStep(float loadWheelRPM, float throttleInput, float vehicleSpeedMs)
    {
        // 必須の参照またはギア比配列が未設定なら、ログを連発せず 0 を返して安全に終了する
        if (_engine == null || _gearsRatio == null || _gearsRatio.Length == 0)
        {
            return 0f;
        }

        // 現在のギア番号が配列の範囲外に出ないように丸める
        _nowGear = Mathf.Clamp(_nowGear, 0, _gearsRatio.Length - 1);

        // 変速判定より先に、現在のエンジン RPM と駆動輪 RPM を取得する
        _engineRPM = _engine.EngineRPM;
        _wheelRPM = loadWheelRPM;

        // 車体前進速度から車輪相当 RPM を求める（0除算を防ぐため半径が正のときのみ計算する）
        // 車輪相当 RPM = (前進速度(m/s) ÷ 円周(m)) × 60秒
        float speedBasedWheelRPM = _wheelRadius > 0f ? (Mathf.Max(0f, vehicleSpeedMs) / (2f * Mathf.PI * _wheelRadius)) * 60f : 0f;

        // 現在のギアにおける車体速度換算のエンジン RPM を変速判定より先に求める
        // 車体速度換算 RPM = 車体速度ベースの車輪 RPM × 現在のギア比 × ファイナル比
        _engineRPMFromSpeed = speedBasedWheelRPM * _gearsRatio[_nowGear] * _finalRatio;

        // ギアの切り替え（オートマ）
        if (_transmission == Transmission.AT)
        {
            // シフト後の経過時間を進める
            _onShiftTime += Time.deltaTime;

            // 変速が発生したかをあとで判定するため、変更前のギア番号を控えておく
            int previousGear = _nowGear;

            // 前回のシフト操作から待機時間が経過していれば変速を判定する
            if (_onShiftTime >= _shiftWaitTime)
            {
                // シフトダウンを先に判定する：エンジン RPM または車体速度換算 RPM が閾値以下、かつ 2 速以上なら 1 段落とす
                if ((_engineRPM <= _atShiftDownRPM || _engineRPMFromSpeed <= _atShiftDownRPM) && (_nowGear > 1))
                {
                    _nowGear--;
                    _onShiftTime = 0f;
                }
                // シフトダウンしない場合のみシフトアップを判定する：最高速ギア未満かつ前進ギア（後進 0 除外）を対象にする
                else if ((_nowGear < _gearsRatio.Length - 1) && (_nowGear != 0))
                {
                    // 1 段上げたギアでの車体速度換算 RPM を計算し、シフトアップ後も低速すぎてすぐ落ちないか確かめる
                    // 次ギア換算 RPM = 車体速度ベースの車輪 RPM × 次ギア比 × ファイナル比
                    float nextGearRPMFromSpeed = speedBasedWheelRPM * _gearsRatio[_nowGear + 1] * _finalRatio;

                    // エンジン RPM がシフトアップ閾値以上、かつ次ギアでの車体速度換算 RPM がシフトダウン閾値より大きければ 1 段上げる
                    if ((_engineRPM >= _atShiftUpRPM) && (nextGearRPMFromSpeed > _atShiftDownRPM))
                    {
                        _nowGear++;
                        _onShiftTime = 0f;
                    }
                }
            }

            // ギアが変化した場合は、新しいギア比で車体速度換算 RPM を更新する
            if (_nowGear != previousGear)
            {
                _engineRPMFromSpeed = speedBasedWheelRPM * _gearsRatio[_nowGear] * _finalRatio;
            }
        }

        // AT 変速判定後の最新ギア比を用いて、クラッチ物理計算用の駆動輪側換算 RPM を求める
        // 車輪側換算 RPM = 駆動輪の RPM × 現在のギア比 × ファイナル比
        _engineRPMFromWheel = _wheelRPM * _gearsRatio[_nowGear] * _finalRatio;

        // 回転差
        _rotateDiff = _engineRPM - _engineRPMFromWheel;

        // クラッチトルク
        // クラッチトルク = 回転差 * 係数
        _currentClutchTorque = _rotateDiff * _clutchCoefficient;

        // エンジン回転数と車体速度換算 RPM の大きい方を使い、減速中もエンジンブレーキが効くようにクラッチをつなぐ
        float effectiveClutchRPM = Mathf.Max(_engineRPM, _engineRPMFromSpeed);
        float clutchConnectRate = Mathf.InverseLerp(_clutchEngageStartRPM, _clutchFullEngageRPM, effectiveClutchRPM);
        _clutchConnectRate = clutchConnectRate;

        // 範囲内に収め、接続率をかける
        _currentClutchTorque = Mathf.Clamp(_currentClutchTorque, -_maxClutchTorque, _maxClutchTorque) * _clutchConnectRate;

        // エンジンの処理を呼び出す
        _engine.EngineStep(_currentClutchTorque, throttleInput);

        // 車輪側のトルク（エンジン側トルクの手入力代わりにクラッチトルクを使用）
        // 車輪側トルク = クラッチトルク * ギア比 * ファイナル比 * 伝達効率
        _wheelTorque = _currentClutchTorque * _gearsRatio[_nowGear] * _finalRatio * _transmissionEfficiency;

        // 駆動輪の総トルクを返す
        return _wheelTorque;
    }

    /// <summary>
    /// 実行時車両設定を受け取りドライブトレインを初期化する。CarController から呼び出す
    /// </summary>
    /// <param name="scriptableObject">合算済みの実行時車両設定</param>
    public void SetSetting(VehicleRuntimeSetting scriptableObject)
    {
        // 設定が null の場合はエラーを出して中断する
        if (scriptableObject == null)
        {
            Debug.LogError("DriveTrainModelにVehicleRuntimeSettingが設定されていません");
            return;
        }

        _setting = scriptableObject;

        // ギア比配列が null なら空配列とし、値があれば要素をコピーする
        if (_setting.GearsRatio == null)
        {
            _gearsRatio = new float[0];
        }
        else
        {
            _gearsRatio = new float[_setting.GearsRatio.Length];    // ギアの長さを合わせる
            for (int i = 0; i < _setting.GearsRatio.Length; i++)
            {
                _gearsRatio[i] = _setting.GearsRatio[i];
            }
        }

        // 駆動系パラメータを設定からコピーする
        _finalRatio = _setting.FinalRatio;
        _wheelRadius = _setting.WheelRadius;
        _transmissionEfficiency = _setting.TransmissionEfficiency;
        _clutchCoefficient = _setting.ClutchCoefficient;
        _maxClutchTorque = _setting.MaxClutchTorque;
        _clutchEngageStartRPM = _setting.ClutchEngageStartRPM;
        _clutchFullEngageRPM = _setting.ClutchFullEngageRPM;
        _atShiftUpRPM = _setting.AtShiftUpRPM;
        _atShiftDownRPM = _setting.AtShiftDownRPM;
        _shiftWaitTime = _setting.ShiftWaitTime;

        // EngineModel が割り当てられている場合のみ設定を転送する（未割り当て時は Awake でエラー済み）
        if (_engine != null)
        {
            _engine.SetSetting(_setting);
        }
    }

    /// <summary>
    /// MTシフトアップ処理。CarController の Update から呼び出す
    /// </summary>
    public void ShiftUp()
    {
        // MT でない場合、またはギア比配列が未設定・空の場合は何もしない
        if (_transmission != Transmission.MT || _gearsRatio == null || _gearsRatio.Length == 0)
            return;

        if(_nowGear < _gearsRatio.Length - 1)
        {
            _nowGear++;
        }
    }

    /// <summary>
    /// MTシフトダウン処理
    /// </summary>
    public void ShiftDown()
    {
        if (_transmission != Transmission.MT)
            return;

        if (_nowGear > 1)
        {
            _nowGear--;
        }
    }

    /// <summary>
    /// 開発用の一括調整などで変速方式を一時的に上書きする。CarController から呼び出す
    /// </summary>
    /// <param name="transmission">上書きする変速方式</param>
    public void SetTransmission(Transmission transmission)
    {
        // 上書き前に必ず初期変速方式を控えておき、あとで元に戻せるようにする
        CaptureDefaultTransmissionIfNeeded();
        _transmission = transmission;
    }

    /// <summary>
    /// 変速方式を初期設定の値へ戻す。CarController から呼び出す
    /// </summary>
    public void ResetTransmissionToDefault()
    {
        // Awake より先に呼ばれた場合でも安全に初期値を控えてから復元する
        CaptureDefaultTransmissionIfNeeded();
        _transmission = _defaultTransmission;
    }

    /// <summary>
    /// 初期変速方式が未保存であれば現在の値を1回だけ保存する。
    /// Awake / SetTransmission / ResetTransmissionToDefault の先頭から呼び出す
    /// </summary>
    private void CaptureDefaultTransmissionIfNeeded()
    {
        // すでに保存済みなら上書きせず、起動時の変速方式を維持する
        if (!_hasDefaultTransmission)
        {
            _defaultTransmission = _transmission;
            _hasDefaultTransmission = true;
        }
    }


}
