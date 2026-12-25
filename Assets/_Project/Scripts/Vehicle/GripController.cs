#if UNITY_EDITOR
using System.Collections.Generic;
#endif
using UnityEngine;

/// <summary>
/// 車輪ごとに触れている地面からグリップを計算し、WheelCollider の摩擦（stiffness）を更新する。
/// CarController と同じ車の GameObject に付ける
/// </summary>
public class GripController : MonoBehaviour
{
    [Tooltip("装着しているタイヤのデータ（TireDataSO）")]
    [SerializeField] private TireDataSO _tire;

    [Tooltip("地面のタグから路面データを引く対応表（SurfaceTableSO）")]
    [SerializeField] private SurfaceTableSO _surfaceTable;

    /// <summary>車両の実行時設定。CarController の Awake から SetSetting で受け取る</summary>
    private VehicleRuntimeSetting _setting;

    /// <summary>開発用の全体グリップ倍率（基準 1.0）</summary>
    private float _globalGripMultiplier = 1.0f;

    /// <summary>摩擦円（Combined Slip）補正を有効にするか</summary>
    private bool _enableFrictionCircle = false;

    /// <summary>摩擦円補正の強さ（0 = 補正なし、1 = フル楕円補正）</summary>
    private float _frictionCircleStrength = 0.70f;

    /// <summary>片軸フルスリップ時でも相手軸に残す最低グリップ維持率（0.1〜1.0）</summary>
    private float _frictionCircleMinRemain = 0.30f;

#if UNITY_EDITOR
    /// <summary>警告を1回だけ出すために、警告済みの地面 GameObject を記録する</summary>
    private readonly HashSet<GameObject> _warnedGrounds = new HashSet<GameObject>();
#endif

    [Header("表示用")]
    [Tooltip("車輪ごとの最終的な前後グリップ（Play 中の確認用で、入力しない）")]
    [SerializeField] private float[] _forwardGrip = new float[4];

    [Tooltip("車輪ごとの最終的な横グリップ（Play 中の確認用で、入力しない）")]
    [SerializeField] private float[] _sidewaysGrip = new float[4];

    [Tooltip("車輪ごとの接地中の路面アセット名（Play 中の確認用で、入力しない）")]
    [SerializeField] private string[] _surfaceNames = new string[4];

    /// <summary>
    /// Inspector での参照の付け忘れを確認する
    /// </summary>
    private void Awake()
    {
        // タイヤまたは路面テーブルが未設定であればエラーを出して知らせる
        if (_tire == null)
        {
            Debug.LogError("GripControllerにTireDataSOが設定されていません");
        }
        if (_surfaceTable == null)
        {
            Debug.LogError("GripControllerにSurfaceTableSOが設定されていません");
        }
    }

    /// <summary>
    /// 車両の実行時設定（VehicleRuntimeSetting）を受け取る。CarController の Awake から呼び出す
    /// </summary>
    /// <param name="setting">合算済みの実行時車両設定</param>
    public void SetSetting(VehicleRuntimeSetting setting)
    {
        _setting = setting;
    }

    /// <summary>
    /// 装着しているタイヤデータを差し替える（null の場合は基準タイヤのまま維持する）。CarController の Awake から呼び出す
    /// </summary>
    /// <param name="tire">新しく装着するタイヤデータ</param>
    public void SetTire(TireDataSO tire)
    {
        // 有効なタイヤデータが渡されたときだけ現在のタイヤを上書きする
        if (tire != null)
        {
            _tire = tire;
        }
    }

    /// <summary>
    /// 開発用の全体グリップ倍率を設定する。CarController.ApplyVehicleSettings から呼び出す
    /// </summary>
    /// <param name="multiplier">全タイヤ・全路面に掛ける倍率（0.1 未満には下げない）</param>
    public void SetGlobalGripMultiplier(float multiplier)
    {
        // グリップが完全に消えないよう下限を 0.1 にそろえて保持する
        _globalGripMultiplier = Mathf.Max(0.1f, multiplier);
    }

    /// <summary>
    /// 摩擦円（Combined Slip）補正の設定を受け取る。CarController.ApplyVehicleSettings から呼び出す
    /// </summary>
    /// <param name="enabled">摩擦円補正を有効にするか</param>
    /// <param name="strength">補正の強さ（0〜1 へクランプ）</param>
    /// <param name="minRemain">片軸フルスリップ時の相手軸最低維持率（0.1〜1.0 へクランプ）</param>
    public void SetFrictionCircleSettings(bool enabled, float strength, float minRemain)
    {
        _enableFrictionCircle = enabled;
        _frictionCircleStrength = Mathf.Clamp01(strength);
        _frictionCircleMinRemain = Mathf.Clamp(minRemain, 0.1f, 1.0f);
    }

    /// <summary>
    /// 各車輪の接地地面からグリップを計算し、WheelCollider の stiffness を更新する。
    /// CarController の FixedUpdate から呼び出す
    /// </summary>
    /// <param name="wheels">車の 4 輪の WheelCollider 配列</param>
    public void GripStep(WheelCollider[] wheels)
    {
        // 必要な設定や配列が揃っていなければ処理を止める
        if (wheels == null || _tire == null || _surfaceTable == null || _setting == null)
        {
            return;
        }

        // 車輪1つずつについて、接地している路面に応じたグリップを計算・反映する
        for (int i = 0; i < wheels.Length; i++)
        {
            WheelCollider wheel = wheels[i];
            if (wheel == null)
            {
                continue;
            }

            // 浮いている（接地していない）車輪は何もしない（グリップ値も表示用も前の値のまま保つ）
            if (!wheel.GetGroundHit(out WheelHit hit) || hit.collider == null)
            {
                continue;
            }

            GameObject groundObject = hit.collider.gameObject;
            string groundTag = groundObject.tag;

            float forwardGrip;
            float sidewaysGrip;
            string surfaceName;

            // 地面のタグで路面テーブルを引く
            if (_surfaceTable.TryGetSurface(groundTag, out SurfaceDataSO surface))
            {
                // 表にあれば、タイヤと路面の相性を取得して前後・横それぞれのグリップを計算する
                float affinity = _tire.GetAffinity(surface);
                forwardGrip = CalculateGrip(_setting.ForwardStiffness, _tire.Grip, affinity, surface.Value, _surfaceTable.MinimumGrip, _globalGripMultiplier);
                sidewaysGrip = CalculateGrip(_setting.SidewaysStiffness, _tire.Grip, affinity, surface.Value, _surfaceTable.MinimumGrip, _globalGripMultiplier);

                // 摩擦円補正が有効なら、縦・横スリップに応じて相手軸のグリップを楕円状に落とす（表に無いタグは維持）
                if (_enableFrictionCircle && _frictionCircleStrength > 0f)
                {
                    ApplyFrictionCircle(hit, ref forwardGrip, ref sidewaysGrip, _surfaceTable.MinimumGrip);
                }

                surfaceName = surface.name;
            }
            else
            {
                // 表に無いタグ、または路面が未割り当ての場合は前後・横とも最低グリップにする
                forwardGrip = _surfaceTable.MinimumGrip;
                sidewaysGrip = _surfaceTable.MinimumGrip;

                // タグ自体は表にあるかで「路面未設定」と「表に無いタグ」を見分ける
                bool hasTagInTable = _surfaceTable.HasTag(groundTag);
                surfaceName = hasTagInTable
                    ? $"路面未設定: {groundTag}"
                    : $"表に無いタグ: {groundTag}";

                // エディター実行中のみ、同じ地面 GameObject につき1回だけ警告を出す
                LogMissingSurfaceWarningOnce(groundObject, groundTag, hasTagInTable);
            }

            // WheelCollider の forwardFriction / sidewaysFriction の stiffness だけを書き換えて戻す
            ApplyWheelFriction(wheel, forwardGrip, sidewaysGrip);

            // Play 中に Inspector で確認できるように表示用配列へ記録する
            if (i < _forwardGrip.Length)
            {
                _forwardGrip[i] = forwardGrip;
                _sidewaysGrip[i] = sidewaysGrip;
                _surfaceNames[i] = surfaceName;
            }
        }
    }

    /// <summary>
    /// 車の基本値・タイヤの強さ・相性・路面の値から最終グリップを計算する。
    /// あとで摩耗の掛け算を1つ足せるように、計算処理を1つのメソッドにまとめている。GripStep から呼び出す
    /// </summary>
    /// <param name="baseStiffness">車の基本摩擦倍率（VehicleSettingSO の値）</param>
    /// <param name="tireGrip">タイヤの強さ（TireDataSO の Grip）</param>
    /// <param name="affinity">タイヤと路面の相性倍率</param>
    /// <param name="surfaceValue">路面の値（SurfaceDataSO の Value）</param>
    /// <param name="minimumGrip">最低グリップ値（SurfaceTableSO の MinimumGrip）</param>
    /// <param name="globalGripMultiplier">開発用の全体グリップ倍率（基準 1.0）</param>
    /// <returns>最低グリップ以上にそろえた最終グリップ値</returns>
    private float CalculateGrip(float baseStiffness, float tireGrip, float affinity, float surfaceValue, float minimumGrip, float globalGripMultiplier)
    {
        // グリップ = 車の基本値 × タイヤの強さ × 路面との相性 × 路面の値 × 開発用全体グリップ倍率
        float grip = baseStiffness * tireGrip * affinity * surfaceValue * globalGripMultiplier;

        // 計算結果が最低グリップを下回ったら、摩擦が消えないように最低グリップにそろえる
        if (grip < minimumGrip)
        {
            grip = minimumGrip;
        }

        return grip;
    }

    /// <summary>
    /// 縦・横スリップ比から Kamm 摩擦円の楕円補正を掛け、グリップが最低値を下回らないよう調整する。
    /// GripStep から呼び出す
    /// </summary>
    /// <param name="hit">車輪の接地情報（forwardSlip / sidewaysSlip を参照）</param>
    /// <param name="forwardGrip">補正対象の前後方向グリップ</param>
    /// <param name="sidewaysGrip">補正対象の横方向グリップ</param>
    /// <param name="minimumGrip">最低グリップ値（SurfaceTableSO の MinimumGrip）</param>
    private void ApplyFrictionCircle(WheelHit hit, ref float forwardGrip, ref float sidewaysGrip, float minimumGrip)
    {
        // 極小値や 0 以下による 0 除算を防ぐため極大スリップの下限を 0.05 にそろえる
        float forwardExtremum = Mathf.Max(0.05f, _setting.ForwardExtremumSlip);
        float sidewaysExtremum = Mathf.Max(0.05f, _setting.SidewaysExtremumSlip);

        // 各軸のスリップ使用率（0〜1）を求める
        float forwardUsage = Mathf.Clamp01(Mathf.Abs(hit.forwardSlip) / forwardExtremum);
        float sidewaysUsage = Mathf.Clamp01(Mathf.Abs(hit.sidewaysSlip) / sidewaysExtremum);

        // 摩擦円の式 sqrt(1 - u^2) で相手軸に残るグリップ維持率を求め、最低維持率を下回らないようにする
        float lateralRemain = Mathf.Max(_frictionCircleMinRemain, Mathf.Sqrt(Mathf.Max(0f, 1f - forwardUsage * forwardUsage)));
        float longitudinalRemain = Mathf.Max(_frictionCircleMinRemain, Mathf.Sqrt(Mathf.Max(0f, 1f - sidewaysUsage * sidewaysUsage)));

        // 補正の強さで 1.0（補正なし）と楕円維持率を補間し、最低グリップ以上で確定する
        float sidewaysFactor = Mathf.Lerp(1.0f, lateralRemain, _frictionCircleStrength);
        float forwardFactor = Mathf.Lerp(1.0f, longitudinalRemain, _frictionCircleStrength);
        forwardGrip = Mathf.Max(minimumGrip, forwardGrip * forwardFactor);
        sidewaysGrip = Mathf.Max(minimumGrip, sidewaysGrip * sidewaysFactor);
    }

    /// <summary>
    /// WheelCollider の forwardFriction と sidewaysFriction の stiffness のみを書き換える。GripStep から呼び出す
    /// </summary>
    /// <param name="wheel">書き換え対象の WheelCollider</param>
    /// <param name="forwardGrip">適用する前後方向の stiffness</param>
    /// <param name="sidewaysGrip">適用する横方向の stiffness</param>
    private void ApplyWheelFriction(WheelCollider wheel, float forwardGrip, float sidewaysGrip)
    {
        // 既存のカーブパラメータを壊さないように構造体を取り出し、stiffness だけ書き換えて戻す
        WheelFrictionCurve forwardFriction = wheel.forwardFriction;
        forwardFriction.stiffness = forwardGrip;
        wheel.forwardFriction = forwardFriction;

        WheelFrictionCurve sidewaysFriction = wheel.sidewaysFriction;
        sidewaysFriction.stiffness = sidewaysGrip;
        wheel.sidewaysFriction = sidewaysFriction;
    }

    /// <summary>
    /// 表に無いタグや路面未設定の地面に対して、エディター実行中のみ地面 GameObject 1つにつき1回警告を出す。
    /// GripStep から呼び出す
    /// </summary>
    /// <param name="groundObject">車輪が触れている地面の GameObject</param>
    /// <param name="groundTag">地面のタグ名</param>
    /// <param name="hasTagInTable">表にタグ自体は登録されているか（true なら路面未設定）</param>
    private void LogMissingSurfaceWarningOnce(GameObject groundObject, string groundTag, bool hasTagInTable)
    {
#if UNITY_EDITOR
        // すでにこの地面 GameObject で警告を出していれば重複させない
        if (!_warnedGrounds.Add(groundObject))
        {
            return;
        }

        if (hasTagInTable)
        {
            // タグは表に一致したが、路面データ（SurfaceDataSO）が未割り当てだった場合
            Debug.LogWarning($"SurfaceTable の路面が未設定: {groundTag}");
        }
        else
        {
            // 表に登録されていないタグの地面に乗った場合
            Debug.LogWarning($"SurfaceTable に無いタグ: {groundTag}(地面: {groundObject.name})");
        }
#endif
    }
}
