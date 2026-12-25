using UnityEngine;

/// <summary>
/// 車両を追従する三人称カメラ。Main Camera に付けて使う。
/// DevVehicleTuningSO が割り当てられていれば、Play 中にカメラ距離や高さをリアルタイム調整できる
/// </summary>
public class VehicleFollowCamera : MonoBehaviour
{
    [Tooltip("追従する車両の Transform")]
    [SerializeField] private Transform _target;

    [Tooltip("開発用一括調整アセット(未設定なら下の値を使用)")]
    [SerializeField] private DevVehicleTuningSO _devTuning;

    [Tooltip("車両の後方に離れる距離(m。DevVehicleTuningSO 未設定・上書きオフ時用)")]
    [SerializeField] private float _distance = 6f;

    [Tooltip("車両の位置からの高さ(m。DevVehicleTuningSO 未設定・上書きオフ時用)")]
    [SerializeField] private float _height = 1.5f;

    [Tooltip("車両の原点から見る注視点の高さ(m。DevVehicleTuningSO 未設定・上書きオフ時用)")]
    [SerializeField] private float _lookHeight = 1f;

    [Tooltip("狙いの位置に追いつくまでのおおよその時間(秒。DevVehicleTuningSO 未設定・上書きオフ時用)")]
    [SerializeField] private float _smoothTime = 0.2f;

    /// <summary>SmoothDamp が使う現在のカメラ移動速度(m/s)</summary>
    private Vector3 _velocity;

    /// <summary>現在適用中の後方距離(m)</summary>
    private float _activeDistance;

    /// <summary>現在適用中のカメラ高さ(m)</summary>
    private float _activeHeight;

    /// <summary>現在適用中の注視点高さ(m)</summary>
    private float _activeLookHeight;

    /// <summary>現在適用中の追従スムージング時間(秒)</summary>
    private float _activeSmoothTime;

    /// <summary>前回設定を読み込んだときの DevVehicleTuningSO 更新カウンタ</summary>
    private int _lastDevTuningRevision = -1;

    /// <summary>
    /// 追従対象の確認と初回カメラ設定の反映を行う。Unity の起動時に自動実行される
    /// </summary>
    private void Awake()
    {
        // 追従対象の付け忘れを起動時に1回だけ知らせる(途中 return せず設定キャッシュは完了させる)
        if (_target == null)
        {
            Debug.LogError("VehicleFollowCameraに追従対象のTransformが設定されていません");
        }

        ApplyCameraSettings();
        _lastDevTuningRevision = _devTuning != null ? _devTuning.Revision : -1;
    }

    /// <summary>
    /// 車両の移動後にカメラ位置と向きを更新する。Unity から毎フレーム呼ばれる
    /// </summary>
    private void LateUpdate()
    {
        // リアルタイム反映が有効で開発用調整アセットが更新されたら設定を取り直す
        if (_devTuning != null && _devTuning.EnableLiveUpdate && _devTuning.Revision != _lastDevTuningRevision)
        {
            ApplyCameraSettings();
            _lastDevTuningRevision = _devTuning.Revision;
        }

        // 追従対象が未設定なら例外を出さずに追従処理を飛ばす
        if (_target == null)
        {
            return;
        }

        // 車の前向きのうち水平成分だけを取り出して、後方の目標位置を求める
        Vector3 vehicleForward = _target.forward;
        vehicleForward.y = 0f;
        vehicleForward = vehicleForward.normalized;
        Vector3 targetPosition = _target.position - vehicleForward * _activeDistance + Vector3.up * _activeHeight;

        // 既存 PVehicleFollowCamera と同様に SmoothDamp で位置を追従させ、注視点へ向ける
        transform.position = Vector3.SmoothDamp(transform.position, targetPosition, ref _velocity, _activeSmoothTime);
        transform.LookAt(_target.position + Vector3.up * _activeLookHeight);
    }

    /// <summary>
    /// 開発用一括調整アセットまたは自身の設定値を実行時キャッシュへ反映する。Awake と LateUpdate から呼び出す
    /// </summary>
    private void ApplyCameraSettings()
    {
        // 開発用アセットでカメラ上書きが有効なときだけ一括調整値を採用する
        if (_devTuning != null && _devTuning.OverrideCamera)
        {
            _activeDistance = _devTuning.CameraDistance;
            _activeHeight = _devTuning.CameraHeight;
            _activeLookHeight = _devTuning.CameraLookHeight;
            _activeSmoothTime = _devTuning.CameraSmoothTime;
        }
        else
        {
            _activeDistance = _distance;
            _activeHeight = _height;
            _activeLookHeight = _lookHeight;
            _activeSmoothTime = _smoothTime;
        }
    }
}
