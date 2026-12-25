# S004 実車諸元ベースの自動物理算出と開発用一括リアルタイム調整

- 状態: 確定
- 根拠の決定: 車両挙動を実車諸元ベース自動算出＋開発用一括リアルタイム調整＋WheelCollider物理補強(案1)へ改修する(2026-12-25、Notion 未反映・全文は作業フォルダ `docs/notion-decisions.md`、前半分)
- 作成日: 2026-12-25(確定日: 2026-12-25)

## 1. 起きてほしいこと

- ユーザーの要望(2026-12-25、柊生):
  - 「現状、エンジンやサスペンション、その他調整というのがかなりめんどくさいと思います。この状態で調整などをするとめんどくさすぎるので、実際に実車のパラメーターで調整できるようにしたいんです。また、挙動が実車とできる限り一致するようにしてほしいのです。」
  - 「とにかく、今の状態だと調整がいろいろなコードのいろいろな変数で管理されているのでめんどくさすぎます。なので、微調整を一括でInspecter や ScriptableObject などから開発用の調整が行えるようにしてほしいです（ゲームをプレイする際のカスタムとは分離します）。」
- 8代目ミニカ(H42A/H42V・3G83・5MT)などの公開諸元(車重・ホイールベース・トレッド・タイヤサイズ表記・最小回転半径・エンジンの公称ピーク・ギア比)と自動車工学の基本指標(前後重量配分・サスペンション固有振動数 Hz・減衰比・ブレーキ前後配分)から、物理エンジン用の数値を自動算出できるようにしたい。
- プレイヤーのパーツカスタム(S002 `TuningPartSO`)とは完全に分離した「開発用の一括調整 ScriptableObject」を作り、Play 中に Inspector で数値を変えたら、Play を止めずに車体・足回り・操作レスポンス・グリップ・カメラへリアルタイムに反映されるようにしたい。
- あわせて、走行中にアクセルを離したときにエンジンブレーキが自然に効くようにし、フットブレーキは実車どおり前後別配分(前寄り)にしたい。

## 2. 選んだ案と理由

- 選んだ案: 案1(`WheelCollider` を土台に活かしつつ、実車諸元からの自動物理算出・開発用一括リアルタイム調整パネル・欠落物理の補強を2段階で入れる)の前半(S004)。既存の `VehicleSettingSO` に実車諸元モード(`_useRealCarSpecs`)を追加して車種1台＝1アセット構造を保ち、開発用の一括調整は新規 `DevVehicleTuningSO` へ分離する。カメラ追従はコード規約4(`Prototype/` に新機能を入れない)に従い `Assets/_Project/Scripts/Vehicle/VehicleFollowCamera.cs` を新設する。更新検知は `OnValidate()` で加算する `Revision` カウンタ方式とし、通常走行時の毎フレーム GC アロケーションをゼロに抑えつつ Play 中の即時反映を実現する。
- 理由: 2026-12-25 にユーザーから「個人的には案1で進めたいです」「あなたのおすすめでいきましょう。」と承認済み。既存の S001〜S003 の資産と `VehicleSettingSO` / `TuningPartSO` の構造を壊さず、後半(S005: アンチロールバー・摩擦円・アッカーマン・車速感応ステア)の土台をきれいに整えるため。

## 3. 作るもの

※共通注意(Android ビルド対策): `DevVehicleTuningSO` と `VehicleSettingSO` の `_revision`・`Revision`・`OnValidate()` は **`#if UNITY_EDITOR` で囲まず** 常にコンパイル対象とする(実機ビルドでは `OnValidate` が呼ばれないだけでコンパイルエラーにならない)。

### 3-1. `DevVehicleTuningSO`(新規)

- 置き場所: `Assets/_Project/Datas/DevVehicleTuningSO.cs`
- 役割: プレイヤー用パーツカスタム(S002)とは完全に分離された、開発者専用の一括微調整 ScriptableObject。全車・カメラで共有して1アセットを使う。
- CreateAssetMenu: `fileName = "DevVehicleTuning"`, `menuName = "ScriptableObjects/DevVehicleTuning"`
- 持つ値(すべて `[Tooltip]` + `[SerializeField] private`、読み取り専用プロパティを公開):
  - `[Header("リアルタイム反映")]`
    - `_enableLiveUpdate` (`bool`, 初期値 `true`): Play 中の Inspector 変更を即時反映するか(false のときは起動時の値のみ使い、Play 中の編集を反映しない)
  - `[Header("操作レスポンス(ボタン入力)")]`
    - `_steerSpeed` (`float`, 1/秒, 初期値 `2.5f`, `Range(0.1f, 15f)`): ハンドルを切る速さ
    - `_steerReturnSpeed` (`float`, 1/秒, 初期値 `4.0f`, `Range(0.1f, 20f)`): ハンドルを離したときに戻る速さ
    - `_throttleRiseSpeed` (`float`, 1/秒, 初期値 `4.0f`, `Range(0.5f, 30f)`): アクセル入力の立ち上がり速度
  - `[Header("開発用の全体挙動倍率(基準=1.0)")]`
    - `_globalGripMultiplier` (`float`, 倍, 初期値 `1.0f`, `Range(0.2f, 3.0f)`): 全タイヤ・全路面の最終グリップ倍率
    - `_globalBrakeMultiplier` (`float`, 倍, 初期値 `1.0f`, `Range(0.2f, 3.0f)`): フットブレーキ全体の倍率
    - `_globalSuspensionStiffnessMultiplier` (`float`, 倍, 初期値 `1.0f`, `Range(0.2f, 3.0f)`): サスペンションバネ全体の倍率
    - `_globalSuspensionDamperMultiplier` (`float`, 倍, 初期値 `1.0f`, `Range(0.2f, 3.0f)`): サスペンションダンパー全体の倍率
    - `_globalEngineTorqueMultiplier` (`float`, 倍, 初期値 `1.0f`, `Range(0.2f, 3.0f)`): エンジン発生トルク全体の倍率
  - `[Header("開発用の変速上書き")]`
    - `_overrideTransmission` (`bool`, 初期値 `false`): true のとき `DriveTrainModel` の AT/MT を下の値で上書きする
    - `_transmissionMode` (`DriveTrainModel.Transmission`, 初期値 `DriveTrainModel.Transmission.AT`): 上書きする変速方式
  - `[Header("カメラ追従の一括調整")]`
    - `_overrideCamera` (`bool`, 初期値 `true`): true のとき `VehicleFollowCamera` の設定を下で上書きする
    - `_cameraDistance` (`float`, m, 初期値 `5.5f`, `Range(2f, 15f)`): 後方距離
    - `_cameraHeight` (`float`, m, 初期値 `1.7f`, `Range(0.5f, 6f)`): カメラ高さ
    - `_cameraLookHeight` (`float`, m, 初期値 `0.9f`, `Range(0f, 3f)`): 注視点高さ
    - `_cameraSmoothTime` (`float`, 秒, 初期値 `0.12f`, `Range(0.01f, 1.0f)`): 追従の滑らかさ
  - 内部更新カウンタ:
    - `private int _revision;` / `public int Revision => _revision;`
- 処理の流れ:
  - `private void OnValidate()` で `_revision++` する。

### 3-2. `VehicleSettingSO`(変更)

- 置き場所: `Assets/_Project/Datas/VehicleSettingSO.cs`
- 役割: 車種ごとの基本性能データ。既存の手入力フィールドをすべて保持したまま、実車諸元から物理値を自動算出するフィールド群を追加する。
- 追加する値(すべて `[Tooltip]` + `[SerializeField] private`、既存フィールド名・型は一切変更・削除しない):
  - `[Header("実車諸元モード")]`
    - `_useRealCarSpecs` (`bool`, 初期値 `false` — 既存アセット互換維持。`TestVehicleSO.asset` で true にする): true のとき以下の実車諸元からタイヤ半径・最大舵角・重心Z・前後サス・前後ブレーキ(およびオプションでトルクカーブ)を自動算出する(クラッチ値は既存フィールドをそのまま使う)
  - `[Header("実車寸法・重量配分")]`
    - `_wheelbase` (`float`, m, 初期値 `2.340f`, `Range(1.0f, 5.0f)`): ホイールベース
    - `_frontTrack` (`float`, m, 初期値 `1.300f`, `Range(0.8f, 2.5f)`): フロントトレッド
    - `_frontWeightDistribution` (`float`, 比率, 初期値 `0.61f`, `Range(0.30f, 0.75f)`): 前軸の重量配分(0.61 = 前61%:後39%)
    - `_minTurningRadius` (`float`, m, 初期値 `4.4f`, `Range(2.5f, 10.0f)`): 最小回転半径(最外輪基準)
  - `[Header("実車タイヤ表記(例: 135/80R12)")]`
    - `_tireWidthMm` (`float`, mm, 初期値 `135f`, `Range(100f, 355f)`): タイヤ幅
    - `_tireAspectRatio` (`float`, %, 初期値 `80f`, `Range(25f, 95f)`): 扁平率
    - `_rimDiameterInch` (`float`, インチ, 初期値 `12f`, `Range(10f, 24f)`): リム径
  - `[Header("実車サスペンション指標")]`
    - `_frontRideFrequencyHz` (`float`, Hz, 初期値 `1.35f`, `Range(0.6f, 4.0f)`): 前輪の固有振動数
    - `_rearRideFrequencyHz` (`float`, Hz, 初期値 `1.45f`, `Range(0.6f, 4.0f)`): 後輪の固有振動数
    - `_dampingRatio` (`float`, 無次元, 初期値 `0.60f`, `Range(0.15f, 1.5f)`): 減衰比 ζ
  - `[Header("実車ブレーキ指標")]`
    - `_brakeMaxDecelG` (`float`, G, 初期値 `0.95f`, `Range(0.3f, 2.0f)`): 最大制動設計G
    - `_frontBrakeBias` (`float`, 比率, 初期値 `0.70f`, `Range(0.50f, 0.90f)`): 前輪ブレーキ配分(0.70 = 前70%:後30%)
  - `[Header("実車エンジン公称値(自動カーブ生成用)")]`
    - `_autoGenerateTorqueCurve` (`bool`, 初期値 `false`): true かつ `_useRealCarSpecs == true` のとき、下の公称ピーク値からトルクカーブを自動生成する
    - `_peakTorqueNm` (`float`, N·m, 初期値 `62.0f`, `Range(10f, 1500f)`): 最大トルク
    - `_peakTorqueRPM` (`float`, RPM, 初期値 `4000f`, `Range(1000f, 12000f)`): 最大トルク発生回転数
    - `_peakPowerPs` (`float`, PS, 初期値 `50.0f`, `Range(10f, 1500f)`): 最高出力(PS)
    - `_peakPowerRPM` (`float`, RPM, 初期値 `6500f`, `Range(2000f, 15000f)`): 最高出力発生回転数
  - 内部更新カウンタ:
    - `private int _revision;` / `public int Revision => _revision;`
    - `private void OnValidate()` で `_revision++` する。

### 3-3. `VehicleRuntimeSetting`(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/VehicleRuntimeSetting.cs`
- 役割: `VehicleSettingSO`・`DevVehicleTuningSO`・S002 パーツ(`StatModifier`)から実行時の最終車両性能を組み立てる純粋 C# クラス。
- フィールド変更(未使用警告ゼロにするため、旧 `_spring`・`_damper`・`_maxBrakeTorque` フィールドは削除して前後別フィールドへ置き換える):
  - 追加フィールド: `_frontSpring`, `_rearSpring`, `_frontDamper`, `_rearDamper`, `_frontMaxBrakeTorque`, `_rearMaxBrakeTorque`, `_wheelbase`, `_frontTrack`, `_useRealCarSpecs`
  - 公開プロパティ:
    - `FrontSpring` / `RearSpring` (既存 `Spring => _frontSpring;` を維持)
    - `FrontDamper` / `RearDamper` (既存 `Damper => _frontDamper;` を維持)
    - `FrontMaxBrakeTorque` / `RearMaxBrakeTorque` (既存 `MaxBrakeTorque => _frontMaxBrakeTorque;` を維持)
    - `Wheelbase` / `FrontTrack` / `UseRealCarSpecs`
    - ほか既存プロパティはすべて維持。
- 算出ロジック(コンストラクタ内。`baseSetting == null` 時は既存の安全初期化に加え `_frontSpring = _rearSpring = 100f;` 等で 0 にならないようにする):
  - **`baseSetting.UseRealCarSpecs == true` のとき**:
    - 異常値ガード: `float safeMass = Mathf.Max(100f, baseSetting.Mass);`、`float safeFrontDist = Mathf.Clamp(baseSetting.FrontWeightDistribution, 0.30f, 0.75f);`、`float safeWheelbase = Mathf.Max(1.0f, baseSetting.Wheelbase);`、`float safeFrontFreq = Mathf.Max(0.5f, baseSetting.FrontRideFrequencyHz);`、`float safeRearFreq = Mathf.Max(0.5f, baseSetting.RearRideFrequencyHz);`、`float safeDampRatio = Mathf.Max(0.1f, baseSetting.DampingRatio);`、`float safeDecelG = Mathf.Max(0.1f, baseSetting.BrakeMaxDecelG);`、`float safeBrakeBias = Mathf.Clamp(baseSetting.FrontBrakeBias, 0.50f, 0.90f);`
    1. **タイヤ半径**:
       - `float sidewallM = (baseSetting.TireWidthMm * 0.001f) * (baseSetting.TireAspectRatio * 0.01f);`
       - `float rimRadiusM = (baseSetting.RimDiameterInch * 0.0254f) * 0.5f;`
       - `_wheelRadius = Mathf.Max(0.1f, rimRadiusM + sidewallM);`
    2. **最大舵角(アッカーマン幾何学)**:
       - `float rSqMinusLSq = baseSetting.MinTurningRadius * baseSetting.MinTurningRadius - safeWheelbase * safeWheelbase;`
       - `rSqMinusLSq > 0.01f` のとき `float rRear = Mathf.Sqrt(rSqMinusLSq) - baseSetting.FrontTrack * 0.5f;`
       - `rRear > 0.1f` なら `_maxSteeringAngle = Mathf.Clamp(Mathf.Atan(safeWheelbase / rRear) * Mathf.Rad2Deg, 10f, 60f);`、そうでなければフォールバック `35f`。
    3. **重心位置**:
       - `float comZ = (safeFrontDist - 0.5f) * safeWheelbase;`
       - `_centerOfMass = new Vector3(baseSetting.CenterOfMass.x, baseSetting.CenterOfMass.y, comZ);`
    4. **前後別サスペンションバネ定数とダンパー**:
       - `float frontCornerMass = Mathf.Max(20f, safeMass * safeFrontDist * 0.5f);`
       - `float rearCornerMass = Mathf.Max(20f, safeMass * (1f - safeFrontDist) * 0.5f);`
       - `float twoPiFront = 2f * Mathf.PI * safeFrontFreq;`
       - `float twoPiRear = 2f * Mathf.PI * safeRearFreq;`
       - `_frontSpring = Mathf.Max(100f, frontCornerMass * twoPiFront * twoPiFront);`
       - `_rearSpring = Mathf.Max(100f, rearCornerMass * twoPiRear * twoPiRear);`
       - `_frontDamper = Mathf.Max(10f, 2f * safeDampRatio * Mathf.Sqrt(_frontSpring * frontCornerMass));`
       - `_rearDamper = Mathf.Max(10f, 2f * safeDampRatio * Mathf.Sqrt(_rearSpring * rearCornerMass));`
    5. **前後別フットブレーキトルク**:
       - `float totalBrakeForceN = safeMass * 9.80665f * safeDecelG;`
       - `float totalBrakeTorqueNm = totalBrakeForceN * _wheelRadius;`
       - `_frontMaxBrakeTorque = Mathf.Max(0f, (totalBrakeTorqueNm * safeBrakeBias) * 0.5f);`
       - `_rearMaxBrakeTorque = Mathf.Max(0f, (totalBrakeTorqueNm * (1f - safeBrakeBias)) * 0.5f);`
    6. **エンジントルクカーブ自動生成(`baseSetting.AutoGenerateTorqueCurve == true` のとき)**:
       - 正常条件: `baseSetting.PeakPowerRPM > baseSetting.PeakTorqueRPM && baseSetting.PeakTorqueRPM > baseSetting.IdleRPM && baseSetting.IdleRPM > 0f && baseSetting.PeakPowerPs > 0f && baseSetting.PeakTorqueNm > 0f`。
       - 正常条件を満たすとき、最高出力点のトルク `float torqueAtPeakPower = (baseSetting.PeakPowerPs * 735.49875f) / (2f * Mathf.PI * baseSetting.PeakPowerRPM / 60f);` を求め、5つのキーフレーム `(0f, PeakTorqueNm * 0.35f)`, `(IdleRPM, PeakTorqueNm * 0.55f)`, `(PeakTorqueRPM, PeakTorqueNm)`, `(PeakPowerRPM, torqueAtPeakPower)`, `(Mathf.Max(RevLimitRPM, PeakPowerRPM + 200f), torqueAtPeakPower * 0.90f)` で `AnimationCurve` を生成し、全キーに `SmoothTangents(i, 0f)` を適用する。
       - 異常値のときは既存の `baseSetting.TorqueCurve` 複製にフォールバックする(もしそれも `null` なら `(0f, 10f)`〜`(7000f, 10f)` の安全な定数カーブを生成して `NullReferenceException` を防ぐ)。
  - **`baseSetting.UseRealCarSpecs == false` のとき**:
    - `VehicleRuntimeSetting` の算出値について既存と互換(`_frontSpring = _rearSpring = baseSetting.Spring;`、`_frontDamper = _rearDamper = baseSetting.Damper;`、`_frontMaxBrakeTorque = _rearMaxBrakeTorque = baseSetting.MaxBrakeTorque;`、ほか従来どおり。`_torqueCurve` が `null` なら安全カーブにフォールバック)。
  - **`ApplyModifiers` の前後対応**:
    - `VehicleStatType.Spring` → `_frontSpring` と `_rearSpring` の両方に適用(`Mathf.Max(100f, ...)` ガード)。
    - `VehicleStatType.Damper` → `_frontDamper` と `_rearDamper` の両方に適用(`Mathf.Max(10f, ...)` ガード)。
    - `VehicleStatType.MaxBrakeTorque` → `_frontMaxBrakeTorque` と `_rearMaxBrakeTorque` の両方に適用(`Mathf.Max(0f, ...)` ガード)。
  - **`ApplyDevTuning(DevVehicleTuningSO devTuning)`**(新規メソッド):
    - `devTuning == null` なら何もしない。
    - `_frontMaxBrakeTorque = Mathf.Max(0f, _frontMaxBrakeTorque * devTuning.GlobalBrakeMultiplier);`
    - `_rearMaxBrakeTorque = Mathf.Max(0f, _rearMaxBrakeTorque * devTuning.GlobalBrakeMultiplier);`
    - `_frontSpring = Mathf.Max(100f, _frontSpring * devTuning.GlobalSuspensionStiffnessMultiplier);`
    - `_rearSpring = Mathf.Max(100f, _rearSpring * devTuning.GlobalSuspensionStiffnessMultiplier);`
    - `_frontDamper = Mathf.Max(10f, _frontDamper * devTuning.GlobalSuspensionDamperMultiplier);`
    - `_rearDamper = Mathf.Max(10f, _rearDamper * devTuning.GlobalSuspensionDamperMultiplier);`
    - `_engineTorqueMultiplier = Mathf.Max(0.1f, _engineTorqueMultiplier * devTuning.GlobalEngineTorqueMultiplier);`

### 3-4. `VehicleTuningController`(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/VehicleTuningController.cs`
- 変更内容:
  - 既存 `BuildRuntimeSetting(VehicleSettingSO baseSetting)` は `BuildRuntimeSetting(baseSetting, null)` へ委譲して互換維持。
  - 新規 `public VehicleRuntimeSetting BuildRuntimeSetting(VehicleSettingSO baseSetting, DevVehicleTuningSO devTuning)` を追加し、`runtimeSetting.ApplyModifiers(allModifiers);` の直後に `if (devTuning != null) { runtimeSetting.ApplyDevTuning(devTuning); }` を呼ぶ。
  - 表示用更新は `FrontMaxBrakeTorque` / `FrontSpring` / `FrontDamper` 等の最終実効値を反映する。

### 3-5. `CarController`(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/CarController.cs`
- フィールド追加(コード規約1を厳守: 計算用フィールドは非シリアライズ `private` とし、Inspector 確認用は末尾の `[Header("表示用")]` へ分離):
  - `[Tooltip("開発用一括調整アセット（未設定なら従来どおり動作）")] [SerializeField] private DevVehicleTuningSO _devTuning;`
  - `[Tooltip("ハンドルを離したときに戻る速度（DevVehicleTuningSO 未設定時用）")] [SerializeField] private float _steerReturnSpeed = 4.0f;`
  - `[Tooltip("スロットルの立ち上がり速度（DevVehicleTuningSO 未設定時用）")] [SerializeField] private float _throttleRiseSpeed = 4.0f;`
  - 非シリアライズ計算用フィールド:
    - `private float _frontMaxBrakeTorque;` / `private float _rearMaxBrakeTorque;`
    - `private float _activeSteerSpeed;` / `private float _activeSteerReturnSpeed;` / `private float _activeThrottleRiseSpeed;`
    - `private int _lastSettingRevision = -1;` / `private int _lastDevTuningRevision = -1;`
  - `[Header("表示用")]`(クラスのフィールド末尾):
    - `[SerializeField] private float _displayFrontMaxBrakeTorque;`
    - `[SerializeField] private float _displayRearMaxBrakeTorque;`
- 処理の流れ:
  1. `Awake()`:
     - `_rb = GetComponent<Rigidbody>();`、`_input = GetComponent<VehicleInput>();` を最初に取得する。
     - 参照チェック(エラーログはすべて `Awake` で1回だけ出し、Play 中のスライダー操作で連発させない):
       - `_rb == null` → `Debug.LogError("CarControllerにRigidbodyが設定されていません");`
       - `_driveTrain == null` → `Debug.LogError("CarControllerにDriveTrainModelが設定されていません");`
       - `_input == null` → `Debug.LogError("VehicleInputを設定してください。");`
       - `_gripController == null` → `Debug.LogError("CarControllerにGripControllerが設定されていません");`
       - `_tuningController == null` → `Debug.LogError("CarControllerにVehicleTuningControllerが設定されていません");`
       - `_setting == null` → `Debug.LogError("CarControllerにVehicle Setting SOが設定されていません！"); return;`
     - `ApplyVehicleSettings();` を呼ぶ。
     - `_lastSettingRevision = _setting.Revision;`、`_lastDevTuningRevision = _devTuning != null ? _devTuning.Revision : -1;` を記録する。
  2. `ApplyVehicleSettings()`(新規 private メソッド):
     - `_setting == null` なら `return`。
     - `runtimeSetting` を構築(`_tuningController != null` なら `BuildRuntimeSetting(_setting, _devTuning)`、そうでなければ `new VehicleRuntimeSetting(_setting)` に `ApplyDevTuning(_devTuning)`)。
     - `_rb != null` のとき `_rb.mass = runtimeSetting.Mass;`、`_rb.centerOfMass = runtimeSetting.CenterOfMass;`。
     - `_maxSteeringAngle = runtimeSetting.MaxSteeringAngle;`、`_frontMaxBrakeTorque = runtimeSetting.FrontMaxBrakeTorque;`、`_rearMaxBrakeTorque = runtimeSetting.RearMaxBrakeTorque;`、`_maxBrakeTorque = _frontMaxBrakeTorque;`、`_maxSideBrakeTorque = runtimeSetting.MaxSideBrakeTorque;`。
     - 表示用 `_displayFrontMaxBrakeTorque = _frontMaxBrakeTorque;`、`_displayRearMaxBrakeTorque = _rearMaxBrakeTorque;` を更新。
     - 操作レスポンスをキャッシュ(これにより `_enableLiveUpdate == false` のときは Play 中に `DevVehicleTuningSO` を変えても反映されない仕様が一貫する):
       - `_activeSteerSpeed = _devTuning != null ? _devTuning.SteerSpeed : _steerSpeed;`
       - `_activeSteerReturnSpeed = _devTuning != null ? _devTuning.SteerReturnSpeed : _steerReturnSpeed;`
       - `_activeThrottleRiseSpeed = _devTuning != null ? _devTuning.ThrottleRiseSpeed : _throttleRiseSpeed;`
     - `_axleInfos != null` のとき、前輪・後輪それぞれの `JointSpring`(前: `FrontSpring`/`FrontDamper`、後: `RearSpring`/`RearDamper`)と `WheelFrictionCurve`、および配列長チェック付きで `motor`/`steering` を適用する(各 `axleInfo` および `leftWheel`/`rightWheel` の null チェック付き)。
     - `_driveTrain != null` のとき `_driveTrain.SetSetting(runtimeSetting);` を呼び、`_devTuning != null && _devTuning.OverrideTransmission` なら `_driveTrain.SetTransmission(_devTuning.TransmissionMode)`、そうでなければ `_driveTrain.ResetTransmissionToDefault()` を呼ぶ。
     - `_gripController != null` のとき `_gripController.SetSetting(runtimeSetting);` と `_gripController.SetGlobalGripMultiplier(_devTuning != null ? _devTuning.GlobalGripMultiplier : 1.0f);` を呼び、`_tuningController != null && _tuningController.SelectedTire != null` なら `_gripController.SetTire(_tuningController.SelectedTire);` を呼ぶ。
  3. `Start()`:
     - `_axleInfos != null && _axleInfos.Count >= 2` かつ各要素が非 null のとき `_wheels[0..3]` を設定する。
  4. `Update()`:
     - **リアルタイム反映チェック(先頭)**: `_setting != null && _devTuning != null && _devTuning.EnableLiveUpdate` のとき、`_setting.Revision != _lastSettingRevision || _devTuning.Revision != _lastDevTuningRevision` なら `ApplyVehicleSettings()` を呼び両 `Revision` を更新する。
     - **入力処理**: `_input != null` のときのみスロットル(`_activeThrottleRiseSpeed`)・ステア(`_activeSteerSpeed` / `_activeSteerReturnSpeed`)・ブレーキ・サイドブレーキ・変速(`_driveTrain != null` ガード付き)を更新する。
     - **速度取得(常に実行)**: `_rb != null` のとき `_speedKmh = _rb.linearVelocity.magnitude * 3.6f;` を更新する(`_input == null` でも車速表示が止まらない)。
  5. `FixedUpdate()`:
     - 先頭で `if (_setting == null || _driveTrain == null || _axleInfos == null || _axleInfos.Count == 0) return;`。
     - 駆動輪集計時に `axleInfo == null` と `leftWheel`/`rightWheel` の null チェックを行い、`_driveWheelCount == 0` なら `return`(0 除算防止)。
     - ブレーキ適用を前後で分ける:
       - `float frontBrake = _frontMaxBrakeTorque * _brakeInput;`
       - `float rearBrake = _rearMaxBrakeTorque * _brakeInput;`
       - `axleInfo.rearWheel` が true なら `brakeTorque = rearBrake + sideBrake`、false(前輪)なら `brakeTorque = frontBrake`。

### 3-6. `DriveTrainModel`(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/DriveTrainModel.cs`
- 変更内容:
  1. `enum Transmission` の番号を明示固定し、末尾追加コメントを添える(`AT = 0, MT = 1`、既存値と完全一致)。
  2. **Awake 実行順に依存しない初期変速方式の保存・復元**:
     - `private Transmission _defaultTransmission;`、`private bool _hasDefaultTransmission;` を追加。
     - `private void CaptureDefaultTransmissionIfNeeded()` で `!_hasDefaultTransmission` のときだけ `_defaultTransmission = _transmission; _hasDefaultTransmission = true;` を実行する。
     - `Awake()`、`public void SetTransmission(Transmission transmission)`、`public void ResetTransmissionToDefault()` の **すべて先頭で** `CaptureDefaultTransmissionIfNeeded()` を呼ぶ(これにより `CarController.Awake()` と `DriveTrainModel.Awake()` のどちらが先に走っても初期値が絶対に壊れない)。
  3. **エンジンブレーキが効くクラッチ接続率**:
     - `DriveTrainStep` のクラッチ接続率計算を以下に変更する:
       ```csharp
       float effectiveClutchRPM = Mathf.Max(_engineRPM, _engineRPMFromSpeed);
       float clutchConnectRate = Mathf.InverseLerp(_clutchEngageStartRPM, _clutchFullEngageRPM, effectiveClutchRPM);
       ```

### 3-7. `GripController`(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/GripController.cs`
- 変更内容:
  - 非シリアライズフィールド `private float _globalGripMultiplier = 1.0f;` と `public void SetGlobalGripMultiplier(float multiplier)`(`_globalGripMultiplier = Mathf.Max(0.1f, multiplier);`)を追加(`CarController.ApplyVehicleSettings` から呼ばれる。これにより `_enableLiveUpdate == false` 時の一貫性も自動で保たれる)。
  - `CalculateGrip` に `float globalGripMultiplier` を掛け、`baseStiffness * tireGrip * affinity * surfaceValue * globalGripMultiplier` を計算したうえで `_surfaceTable.MinimumGrip` で下限クランプする。

### 3-8. `VehicleFollowCamera`(新規 — `Prototype/PVehicleFollowCamera` の本番版)

- 置き場所: `Assets/_Project/Scripts/Vehicle/VehicleFollowCamera.cs`(コード規約4に従い `Prototype/` に新機能を追加せず `Vehicle/` に新設)
- 役割: 車両を追従する三人称カメラ。`DevVehicleTuningSO` から Play 中にカメラ設定をリアルタイム調整できる。
- 持つ値(すべて `[Tooltip]` + `[SerializeField] private`):
  - `_target` (`Transform`): 追従する車両
  - `_devTuning` (`DevVehicleTuningSO`): 開発用一括調整アセット(任意)
  - `_distance` (`float`, 初期値 `6f`), `_height` (`float`, 初期値 `1.5f`), `_lookHeight` (`float`, 初期値 `1f`), `_smoothTime` (`float`, 初期値 `0.2f`): `_devTuning` 未設定または `_overrideCamera == false` 時のフォールバック値
  - 非シリアライズ: `_velocity` (`Vector3`)、`_activeDistance` / `_activeHeight` / `_activeLookHeight` / `_activeSmoothTime`、`_lastDevTuningRevision = -1`
- 処理の流れ:
  - `Awake()`: `_target == null` なら `Debug.LogError("VehicleFollowCameraに追従対象のTransformが設定されていません");` を1回出す(途中 `return` なし)。`ApplyCameraSettings()` を呼び `_lastDevTuningRevision` を記録。
  - `ApplyCameraSettings()`: `_devTuning != null && _devTuning.OverrideCamera` なら `_devTuning` の値を、そうでなければ自身の `_distance` 等を `_active*` へコピー。
  - `LateUpdate()`: `_devTuning != null && _devTuning.EnableLiveUpdate && _devTuning.Revision != _lastDevTuningRevision` なら `ApplyCameraSettings()` を呼び `_lastDevTuningRevision` を更新。`_target == null` なら `return`。以降は `_active*` を使って既存 `PVehicleFollowCamera` と同じ `SmoothDamp` + `LookAt` を実行する。

### 3-9. 未設定・途中 `return` 時の後続変数追跡表(コード規約10 & 点検項目3)

| 発生経路 | あとで使われる変数 | 使う場所 | 値が入るか / どう動くか |
|---|---|---|---|
| `CarController.Awake` で `_setting == null` (`return`) | `_rb`, `_input`, `_frontMaxBrakeTorque` 等 | `Update` / `FixedUpdate` | `_rb`/`_input` は `return` 前に取得済み。`Update` はリアルタイム再適用をスキップしつつ車速取得は安全。`FixedUpdate` は先頭の `_setting == null` ガードで完全に止まる |
| `CarController.Awake` で `_input == null`(途中 `return` なし) | `_input`, `_speedKmh` | `Update` / `FixedUpdate` | `Awake` は `_setting != null` なら最後まで通り全物理設定が完了。`Update` は入力処理だけスキップし、`_speedKmh` とリアルタイム反映は正常に動き続ける |
| `CarController` で `_rb == null` / `_driveTrain == null` / `_gripController == null` / `_tuningController == null` | 各参照 | `Awake` / `Update` / `FixedUpdate` | すべて `Awake` で1回だけ `Debug.LogError` を出し、`Update`・`FixedUpdate`・`ApplyVehicleSettings` の各呼び出し前に null ガードがあるため例外もログ連発も起きない |
| `CarController` で `_devTuning == null` | `_devTuning` | `ApplyVehicleSettings` / `Update` | 任意参照のためエラーなし。既存値(`_steerSpeed` / 倍率 `1.0f`)にフォールバック |
| `CarController` で `_axleInfos` 空/要素不足/null または駆動輪 0 個 | `_axleInfos`, `_wheels`, `_driveWheelCount` | `Start` / `ApplyVehicleSettings` / `FixedUpdate` | 配列長と null をチェックして安全にスキップ・終了(0 除算 NaN なし) |
| `CarController.Awake` と `DriveTrainModel.Awake` の順序不定 | `_defaultTransmission`, `_transmission` | `ApplyVehicleSettings` / `DriveTrainModel` | `CaptureDefaultTransmissionIfNeeded()` によりどちらが先に走っても初期変速方式が確実に1回だけ保存される |
| `VehicleFollowCamera.Awake` で `_target == null`(途中 `return` なし) | `_target` | `LateUpdate` | `Awake` でエラー1回、`LateUpdate` 先頭の `if (_target == null) return;` で例外なし |

## 4. 数値(8代目ミニカ H42A/H42V 3G83 5MT 基準値)

点検合格後に指示役が Unity CLI で `TestVehicleSO.asset` と新規 `DevVehicleTuning.asset` へ設定する値(算出値は C# `float` 検算済み):

| 名前 | 値 | 単位 | 置き場所 | メモ |
|---|---|---|---|---|
| `_useRealCarSpecs` | `true` | bool | `TestVehicleSO.asset` | 実車諸元モード ON |
| `_mass` | `700` | kg | `TestVehicleSO.asset` | 既存公称値(変更なし) |
| `_wheelbase` | `2.340` | m | `TestVehicleSO.asset` | ミニカ H42 公称値 |
| `_frontTrack` | `1.300` | m | `TestVehicleSO.asset` | ミニカ H42 公称値 |
| `_frontWeightDistribution` | `0.61` | 比率 | `TestVehicleSO.asset` | 軽FF標準(重心Z ≈ `+0.257 m`) |
| `_minTurningRadius` | `4.4` | m | `TestVehicleSO.asset` | ミニカ H42 公称値(算出舵角 ≈ `37.3°`) |
| `_tireWidthMm` / `_tireAspectRatio` / `_rimDiameterInch` | `135` / `80` / `12` | mm / % / inch | `TestVehicleSO.asset` | 純正 `135/80R12`(算出半径 = `0.2604 m`) |
| `_frontRideFrequencyHz` / `_rearRideFrequencyHz` | `1.35` / `1.45` | Hz | `TestVehicleSO.asset` | 算出バネ: 前 ≈ `15,361 N/m`、後 ≈ `11,330 N/m` |
| `_dampingRatio` | `0.60` | 無次元 | `TestVehicleSO.asset` | 算出ダンパー: 前 ≈ `2,173`、後 ≈ `1,492 N·s/m` |
| `_brakeMaxDecelG` / `_frontBrakeBias` | `0.95` / `0.70` | G / 比率 | `TestVehicleSO.asset` | 算出ブレーキ: 前1輪 ≈ `594 N·m`、後1輪 ≈ `255 N·m` |
| `_autoGenerateTorqueCurve` | `false` | bool | `TestVehicleSO.asset` | 既存3G83公称カーブ使用(公称値 `62 N·m @ 4000` / `50 PS @ 6500` も入力) |
| `_clutchCoefficient` / `_maxClutchTorque` | `0.05` / `100` | N·m/RPM / N·m | `TestVehicleSO.asset` | 1速発振を防ぐ安定値(Play実測検証済み) |
| `_clutchEngageStartRPM` / `_clutchFullEngageRPM` | `900` / `2200` | RPM | `TestVehicleSO.asset` | 発進の半クラ域(3000 → 2200) |
| `_enableLiveUpdate` | `true` | bool | `DevVehicleTuning.asset` | Play 中リアルタイム反映 ON |
| `_steerSpeed` / `_steerReturnSpeed` / `_throttleRiseSpeed` | `2.5` / `4.0` / `4.0` | 1/秒 | `DevVehicleTuning.asset` | ボタン操作の初期値 |
| 開発用全体倍率 5項目 | すべて `1.0` | 倍 | `DevVehicleTuning.asset` | 基準状態は実車計算値そのまま |
| `_overrideCamera` / Distance / Height / LookHeight / SmoothTime | `true` / `5.5` / `1.7` / `0.9` / `0.12` | — / m / m / m / 秒 | `DevVehicleTuning.asset` | カメラ一括調整の初期値 |

## 5. 触ってよいファイル

- 新しく作る:
  - `Assets/_Project/Datas/DevVehicleTuningSO.cs`
  - `Assets/_Project/Scripts/Vehicle/VehicleFollowCamera.cs`
- 変える:
  - `Assets/_Project/Datas/VehicleSettingSO.cs`
  - `Assets/_Project/Scripts/Vehicle/VehicleRuntimeSetting.cs`
  - `Assets/_Project/Scripts/Vehicle/VehicleTuningController.cs`
  - `Assets/_Project/Scripts/Vehicle/CarController.cs`
  - `Assets/_Project/Scripts/Vehicle/DriveTrainModel.cs`
  - `Assets/_Project/Scripts/Vehicle/GripController.cs`
- 上記以外は変えない(`TuningPartSO.cs`、`EngineModel.cs`、`Prototype/` 配下、シーンやアセットは触らない)。

## 6. Unity での設定内容(点検合格後に指示役が CLI で実施)

1. `Assets/_Project/Datas/DevVehicleTuning.asset` を作成し、4節の初期値を設定する。
2. `Assets/_Project/Datas/VehicleDatas/TestVehicleSO.asset` に、4節の実車諸元値・クラッチ値を設定する(`_useRealCarSpecs = true`)。
3. `Assets/_Project/Scenes/VehicleTest.unity` 上で:
   - `TestVehicle_NewCarCon` の `CarController._devTuning` に `DevVehicleTuning.asset` を割り当てる。
   - `TestVehicle_NewCarCon` の `VehicleTuningController._equippedParts` を空(ノーマル実車基準状態)にする。
   - `Main Camera` の `PVehicleFollowCamera` を無効化(`enabled = false`)し、新設の `VehicleFollowCamera` を追加して `_target = TestVehicle_NewCarCon`、`_devTuning = DevVehicleTuning.asset` を割り当てる。
   - シーンを保存する。

## 7. 受け入れ条件

Unity の `VehicleTest` シーン(`TestCourse_v01`)で確かめる項目(ノーマル状態＋`DevVehicleTuning.asset` 割り当て済み)。全部「はい」なら完成。

- [ ] コンパイルエラーと警告がない(`unity recompile` でエラー0・警告0)
- [ ] Play 中に `TestVehicle_NewCarCon` の `Rigidbody` Inspector (`Info > Center of Mass`) で、Z が約 `0.257` になっている(前軸 61% 重量配分の反映確認)
- [ ] Play 中に `Collider_FL`(前輪)の `WheelCollider` Inspector で、`Radius` が約 `0.2604`、`Spring` が約 `15361`、`Damper` が約 `2173` になっている
- [ ] Play 中に `Collider_RL`(後輪)の `WheelCollider` Inspector で、`Spring` が約 `11330`、`Damper` が約 `1492` と前輪より柔らかく設定されている
- [ ] Play 中に `TestVehicle_NewCarCon` の `CarController` Inspector で、`_maxSteeringAngle` が約 `37.3`、`_displayFrontMaxBrakeTorque` が約 `594`、`_displayRearMaxBrakeTorque` が約 `255` になっている(※前後 `WheelCollider.brakeTorque` への個別渡し忘れは⑤点検コードレビューでも必ず確認する)
- [ ] メインストレートで 60km/h 程度まで加速したあとブレーキ(`Left Shift`)を踏むと、以前の仮数値(100 N·m)より明らかにしっかり減速してコーナー手前で止まれる
- [ ] メインストレートで 60km/h 程度(3速以上)まで加速したあとアクセルを離すと、`DriveTrainTest` の `DriveTrainModel` Inspector で `_clutchConnectRate` が `1` のまま維持され、`_currentClutchTorque` がマイナス値になってエンジンブレーキで減速する
- [ ] **Play を止めずに** `DevVehicleTuning.asset` の `_globalSuspensionStiffnessMultiplier` を `1.0` → `2.0` に変えた瞬間、`Collider_FL` の `WheelCollider` Inspector 上の `Spring` が約 `30722` にリアルタイム変化する(`Revision` 検知＋`ApplyDevTuning`＋再反映の確認。確認後 `1.0` に戻す)
- [ ] **Play を止めずに** `DevVehicleTuning.asset` の `_globalGripMultiplier` を `1.0` → `0.4` に変えた瞬間、`Collider_FL` の `WheelCollider` Inspector 上の `Forward/Sideways Friction > Stiffness` および `GripController` の表示値が `0.8` → `0.32` にリアルタイム変化し、走っても滑りやすくなる(確認後 `1.0` に戻す)
- [ ] **Play を止めずに** `DevVehicleTuning.asset` の `_cameraDistance` を `5.5` → `9.0` に変えた瞬間、Game 画面のカメラ距離がリアルタイムに離れる(確認後 `5.5` に戻す)
- [ ] **Play を止めずに** `DevVehicleTuning.asset` の `_overrideTransmission` を ON(`MT`)にすると `DriveTrainTest` の `_transmission` が `MT` になり、OFF に戻すと元の `AT` へ復帰する
- [ ] **Play を止めずに** `DevVehicleTuning.asset` の `_enableLiveUpdate` を `false` にした状態で `_cameraDistance` や `_globalGripMultiplier` を変えても反映されず、`true` に戻すと反映される
- [ ] Play を止めて `TestVehicle_NewCarCon` の `VehicleTuningController._equippedParts` に `Part_Suspension_Sports` を追加して Play したとき、`Collider_FL` の `Spring` が約 `23042`(1.5倍)になり、既存の S002 パーツが引き続き効いている

## 8. 対象外

- アンチロールバー(スタビライザー)、摩擦円(Combined Slip)、左右別のアッカーマン舵角、車速に応じた最大舵角制限(これらは後半の S005 で実装する)
- `WheelCollider` の廃止・フル自作物理への移行
- 既存の S002 パーツアセット(`Part_Brake_Sports` の倍率 3倍など)の数値調整(S005 完了後の基準挙動調整フェーズでまとめて見直す)
- `VehicleSettingSO` のカスタム Inspector UI(グラフ描画など)

## 9. 未決定

- なし(2026-12-25 にユーザーから「案1・2段階・おすすめで」承認済み。コールドリードで見つかった仕様の穴・実行順バグ・数値検算ズレもすべて 3〜7節へ反映して解消)

## 10. 実装前確認での回答と Play 検証での追加修正

### 実装前確認での回答(2026-12-25)
1. `VehicleTuningController` の表示用フィールドは既存を維持し、前輪代表値(`FrontMaxBrakeTorque` / `FrontSpring` / `FrontDamper`)を反映する。
2. `CarController.ApplyVehicleSettings()` の前後判定は既存 `axleInfo.rearWheel` で行う。
3. `CarController` の参照エラーログは `Awake` で全参照チェックして1回だけ出力し、`ApplyVehicleSettings()` 内では重複ログを出さない。

### Play 検証で見つかった発振への修正(2026-12-25)
- Play 確認で AT が 1速からシフトアップしない現象が発生。実走ログ計測の結果、Unity `WheelCollider` のデフォルト `ConfigureVehicleSubsteps(5f, 12, 1)` により時速 `18.0 km/h (= 5.0 m/s)` を超えた瞬間に物理サブステップが 12 → 1 へ減少し、実車タイヤ半径(`0.2604 m`)× 1速ギア比(`18.4`)× クラッチ係数との組み合わせで車輪 RPM が毎フレーム発振し 18.5 km/h で頭打ちになっていたことが判明。
- 対策として `CarController.ApplyWheelSettings` に `wheel.ConfigureVehicleSubsteps(5f, 12, 15);` を追加し、`TestVehicleSO.asset` のクラッチ値を安定値(`_clutchCoefficient = 0.05`, `_maxClutchTorque = 100`, `_clutchFullEngageRPM = 2200`)へ調整した。

