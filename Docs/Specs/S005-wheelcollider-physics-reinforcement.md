# S005 WheelCollider の実車物理補強（アンチロールバー・摩擦円・アッカーマン・車速ステア）

- 状態: 確定
- 根拠の決定: 車両挙動を実車諸元ベース自動算出＋開発用一括リアルタイム調整＋WheelCollider物理補強(案1)へ改修する(2026-12-25、Notion 未反映・全文は作業フォルダ `docs/notion-decisions.md`、後半分)
- 作成日: 2026-12-25(確定日: 2026-12-25)

## 1. 起きてほしいこと

- ユーザーの要望(2026-12-25、柊生):
  - 「個人的には案1で進めたいです。もしそれで今後何か不都合があった場合は仕方がないのでフル自作という形にします。」
  - 「あなたのおすすめでいきましょう。」(前半 S004 → 後半 S005 の2段階構成)
- S004 で整えた実車諸元ベース＋開発用リアルタイム一括調整の土台の上に、Unity 標準の `WheelCollider` に欠けている実車物理3要素（**アンチロールバー・摩擦円・アッカーマン舵角**）と、スマホのボタン操作でも高速域で破綻せず走れる **車速感応ステアリング補助** を追加したい。
- 4つの機能はすべて `DevVehicleTuningSO` から ON/OFF や強さを Play 中にリアルタイム調整でき、違いを走りながら即座に確認できるようにしたい。

## 2. 選んだ案と理由

- 選んだ案: 案1の後半(S005)。既存の S004 構造(`VehicleSettingSO`・`DevVehicleTuningSO`・`VehicleRuntimeSetting`・`CarController`・`GripController`)をそのまま拡張し、新規ファイルを増やさず5ファイルの変更で4要素を実装する。全パラメータは S004 と同じ `_enableLiveUpdate`＋`Revision` キャッシュ方式に統一し、通常走行時の GC 負荷をゼロに保つ。
- 理由: `WheelCollider` の安定した接地・衝突判定と Android 60fps の軽さを保ちつつ、「内輪が浮いて空転しやすい」「フルブレーキしながらでも普通に曲がれてしまう」「高速域でボタン操作がピーキーになる」という3大弱点を根本解消するため。

## 3. 作るもの

※共通注意: S004 と同様に、`DevVehicleTuningSO` や `VehicleSettingSO` の `OnValidate()` / `Revision` 連携は `#if UNITY_EDITOR` で囲まず常にコンパイル対象とする。また、`DevVehicleTuningSO._enableLiveUpdate == false` のときは、今回追加する4要素のパラメータ変更も Play 中に反映されないよう `ApplyVehicleSettings()` 経由でキャッシュして統一する。

### 3-1. `DevVehicleTuningSO`(変更)

- 置き場所: `Assets/_Project/Datas/DevVehicleTuningSO.cs`
- 追加する値(全11項目。すべて `[Tooltip]` + `[SerializeField] private`、既存フィールドは変更・削除しない)と読み取り専用プロパティ名:
  - `[Header("アンチロールバー(スタビライザー)")]`
    - `_enableAntiRollBar` (`bool`, 初期値 `true`) → `EnableAntiRollBar`: アンチロールバーを有効にするか
    - `_globalAntiRollMultiplier` (`float`, 倍, 初期値 `1.0f`, `Range(0f, 3.0f)`) → `GlobalAntiRollMultiplier`: アンチロールバー剛性の全体倍率
  - `[Header("摩擦円(Combined Slip)")]`
    - `_enableFrictionCircle` (`bool`, 初期値 `true`) → `EnableFrictionCircle`: 縦横スリップの摩擦円補正を有効にするか
    - `_frictionCircleStrength` (`float`, 比率, 初期値 `0.70f`, `Range(0f, 1.0f)`) → `FrictionCircleStrength`: 摩擦円補正の強さ(`0` = 補正なし、`1` = フル楕円補正)
    - `_frictionCircleMinRemain` (`float`, 比率, 初期値 `0.30f`, `Range(0.1f, 1.0f)`) → `FrictionCircleMinRemain`: 片軸フルスリップ時でも相手軸に残す最低グリップ維持率
  - `[Header("アッカーマン舵角")]`
    - `_enableAckermann` (`bool`, 初期値 `true`) → `EnableAckermann`: 左右前輪にアッカーマン舵角差を付けるか
    - `_ackermannFactor` (`float`, 比率, 初期値 `1.0f`, `Range(0f, 1.0f)`) → `AckermannFactor`: アッカーマン適用率(`0` = 左右平行、`1` = 100% アッカーマン)
  - `[Header("車速感応ステアリング補助")]`
    - `_enableSpeedSensitiveSteer` (`bool`, 初期値 `true`) → `EnableSpeedSensitiveSteer`: 車速に応じて最大舵角を抑えるか
    - `_steerLimitStartSpeedKmh` (`float`, km/h, 初期値 `20f`, `Range(0f, 100f)`) → `SteerLimitStartSpeedKmh`: この車速以下は最大舵角を 100% 維持
    - `_steerLimitMaxSpeedKmh` (`float`, km/h, 初期値 `100f`, `Range(20f, 250f)`) → `SteerLimitMaxSpeedKmh`: この車速以上で最小舵角率に到達
    - `_highSpeedSteerRatio` (`float`, 比率, 初期値 `0.25f`, `Range(0.05f, 1.0f)`) → `HighSpeedSteerRatio`: 高速時の最大舵角率(例: `0.25` で 25%)

### 3-2. `VehicleSettingSO`(変更)

- 置き場所: `Assets/_Project/Datas/VehicleSettingSO.cs`
- 追加する値(2項目。すべて `[Tooltip]` + `[SerializeField] private`、既存フィールドは変更・削除しない)と読み取り専用プロパティ名:
  - `[Header("実車アンチロールバー指標")]`
    - `_frontAntiRollRatio` (`float`, 比率, 初期値 `0.35f`, `Range(0f, 1.5f)`) → `FrontAntiRollRatio`: 前輪バネ定数に対する前アンチロールバー剛性の比率
    - `_rearAntiRollRatio` (`float`, 比率, 初期値 `0.25f`, `Range(0f, 1.5f)`) → `RearAntiRollRatio`: 後輪バネ定数に対する後アンチロールバー剛性の比率

### 3-3. `VehicleRuntimeSetting`(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/VehicleRuntimeSetting.cs`
- 追加するフィールドと読み取り専用プロパティ:
  - `private float _frontAntiRollStiffness;` / `public float FrontAntiRollStiffness => _frontAntiRollStiffness;` (N/m)
  - `private float _rearAntiRollStiffness;` / `public float RearAntiRollStiffness => _rearAntiRollStiffness;` (N/m)
- 算出ロジック:
  - `baseSetting == null` 時: `_frontAntiRollStiffness = 0f;`、`_rearAntiRollStiffness = 0f;`。
  - 通常コンストラクタ(`UseRealCarSpecs` の true / false に関わらず、算出またはコピーした `_frontSpring` / `_rearSpring` を基に算出):
    - `_frontAntiRollStiffness = Mathf.Max(0f, _frontSpring * Mathf.Max(0f, baseSetting.FrontAntiRollRatio));`
    - `_rearAntiRollStiffness = Mathf.Max(0f, _rearSpring * Mathf.Max(0f, baseSetting.RearAntiRollRatio));`
  - `ApplyModifiers(...)` 後: 基準車バネから決まった `_frontAntiRollStiffness` / `_rearAntiRollStiffness` は維持する(S002 のバネ交換パーツとは別部品扱い)。
  - `ApplyDevTuning(DevVehicleTuningSO devTuning)` 内:
    - `devTuning.EnableAntiRollBar` が `false` なら `_frontAntiRollStiffness = 0f;`、`_rearAntiRollStiffness = 0f;`。
    - `true` なら `_frontAntiRollStiffness = Mathf.Max(0f, _frontAntiRollStiffness * Mathf.Max(0f, devTuning.GlobalAntiRollMultiplier));`、`_rearAntiRollStiffness = Mathf.Max(0f, _rearAntiRollStiffness * Mathf.Max(0f, devTuning.GlobalAntiRollMultiplier));`。

### 3-4. `CarController`(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/CarController.cs`
- 追加する非シリアライズ計算用フィールド(規約1に従い `[Header("表示用")]` より上に配置。初期値は `_devTuning == null` 時の安全な既定値と一致させる):
  - `private float _frontAntiRollStiffness;` / `private float _rearAntiRollStiffness;`
  - `private float _wheelbase = 2.340f;` / `private float _frontTrack = 1.300f;`
  - `private bool _activeEnableAntiRollBar = true;`
  - `private bool _activeEnableAckermann = true;` / `private float _activeAckermannFactor = 1.0f;`
  - `private bool _activeEnableSpeedSensitiveSteer = false;`
  - `private float _activeSteerLimitStartSpeedKmh = 20f;` / `private float _activeSteerLimitMaxSpeedKmh = 100f;` / `private float _activeHighSpeedSteerRatio = 0.25f;`
- 末尾 `[Header("表示用")]` に追加する確認用フィールド:
  - `[Tooltip("車速感応制限後の現在の最大舵角（度）。Play 中の確認用で、入力しない")] [SerializeField] private float _displayEffectiveMaxSteerAngle;`
  - `[Tooltip("左前輪へ適用中の舵角（度）。Play 中の確認用で、入力しない")] [SerializeField] private float _displayLeftSteerAngle;`
  - `[Tooltip("右前輪へ適用中の舵角（度）。Play 中の確認用で、入力しない")] [SerializeField] private float _displayRightSteerAngle;`
- 処理の流れ:
  1. `ApplyVehicleSettings()` 内:
     - `_frontAntiRollStiffness = runtimeSetting.FrontAntiRollStiffness;`
     - `_rearAntiRollStiffness = runtimeSetting.RearAntiRollStiffness;`
     - `_wheelbase = runtimeSetting.Wheelbase;`
     - `_frontTrack = runtimeSetting.FrontTrack;`
     - `_devTuning != null` のとき各設定を `_devTuning` から `_active*` へキャッシュする。`_devTuning == null` のときは明示的に `else` で既定値を入れる（車両本来の構造であるアンチロール ON・アッカーマン ON(`1.0f`)は有効、開発パネルで制御する補助・調整機能である車速ステアと摩擦円は OFF とする）。
     - `_gripController != null` のとき `_gripController.SetFrictionCircleSettings(...)` を呼ぶ(`_devTuning != null` なら `EnableFrictionCircle`, `FrictionCircleStrength`, `FrictionCircleMinRemain`、`null` なら `false, 0f, 0.3f`)。
  2. `FixedUpdate()` 内:
     - **車速感応ステアリング制限**:
       - `float effectiveMaxSteer = _maxSteeringAngle;`
       - `_activeEnableSpeedSensitiveSteer && _rb != null` のとき、`float currentSpeedKmh = _rb.linearVelocity.magnitude * 3.6f;`、`float maxSpeed = Mathf.Max(_activeSteerLimitStartSpeedKmh + 1f, _activeSteerLimitMaxSpeedKmh);`、`float speedT = Mathf.InverseLerp(_activeSteerLimitStartSpeedKmh, maxSpeed, currentSpeedKmh);`、`effectiveMaxSteer = _maxSteeringAngle * Mathf.Lerp(1.0f, _activeHighSpeedSteerRatio, speedT);`。
       - `_displayEffectiveMaxSteerAngle = effectiveMaxSteer;`
       - `float centerSteering = effectiveMaxSteer * _steeringInput;`
     - **アッカーマン左右別舵角の計算**(private メソッド `CalculateAckermannAngles(float centerAngleDeg, out float leftAngleDeg, out float rightAngleDeg)`):
       - `!_activeEnableAckermann || _activeAckermannFactor <= 0f || Mathf.Abs(centerAngleDeg) < 0.01f || _wheelbase <= 0.1f || _frontTrack <= 0.1f` なら `leftAngleDeg = centerAngleDeg; rightAngleDeg = centerAngleDeg; return;`。
       - `float absDeg = Mathf.Abs(centerAngleDeg);`
       - `float tanAngle = Mathf.Tan(absDeg * Mathf.Deg2Rad);`
       - `tanAngle <= 0.0001f` なら左右とも `centerAngleDeg` を返して 0 除算を防ぐ。
       - `float turnRadius = _wheelbase / tanAngle;`
       - `float halfTrack = _frontTrack * 0.5f;`
       - `float innerAngle = Mathf.Atan(_wheelbase / Mathf.Max(0.1f, turnRadius - halfTrack)) * Mathf.Rad2Deg;`
       - `float outerAngle = Mathf.Atan(_wheelbase / (turnRadius + halfTrack)) * Mathf.Rad2Deg;`
       - `float blendedInner = Mathf.Clamp(Mathf.Lerp(absDeg, innerAngle, _activeAckermannFactor), 0f, 65f);`
       - `float blendedOuter = Mathf.Clamp(Mathf.Lerp(absDeg, outerAngle, _activeAckermannFactor), 0f, 65f);`
       - `centerAngleDeg > 0f`(右旋回)なら `leftAngleDeg = blendedOuter; rightAngleDeg = blendedInner;`、負(左旋回)なら `leftAngleDeg = -blendedInner; rightAngleDeg = -blendedOuter;`。
       - 操舵車軸(`axleInfo.steering`)へ **既存の null チェックを維持したまま** `if (axleInfo.leftWheel != null) axleInfo.leftWheel.steerAngle = leftSteerAngle;`、`if (axleInfo.rightWheel != null) axleInfo.rightWheel.steerAngle = rightSteerAngle;` を適用し、表示用 `_displayLeftSteerAngle` / `_displayRightSteerAngle` を更新する。
     - **アンチロールバーの力適用**(各車軸ループ内、private メソッド `ApplyAntiRollBar(WheelCollider leftWheel, WheelCollider rightWheel, float stiffness)`):
       - `!_activeEnableAntiRollBar || stiffness <= 0f || _rb == null || leftWheel == null || rightWheel == null` なら何もしない。
       - 左右それぞれのサスペンション **伸び量（単位: メートル [m]、`0` = 最圧縮、`suspensionDistance` = 最伸長・非接地）** を private メソッド `GetWheelExtension(WheelCollider wheel, out bool grounded)` で求める:
         - `grounded = wheel.GetGroundHit(out WheelHit hit);`
         - `if (!grounded || wheel.suspensionDistance <= 0.001f) return Mathf.Max(0f, wheel.suspensionDistance);`
         - `return Mathf.Clamp(-wheel.transform.InverseTransformPoint(hit.point).y - wheel.radius, 0f, wheel.suspensionDistance);`
       - 左右伸び量の差 `[m]` に剛性 `[N/m]` を掛けて反力 `[N]` を求める（次元が `[m] × [N/m] = [N]` で一致）:
         - `float antiRollForce = (extensionL - extensionR) * stiffness;`
         - `if (groundedL) _rb.AddForceAtPosition(leftWheel.transform.up * -antiRollForce, leftWheel.transform.position);`
         - `if (groundedR) _rb.AddForceAtPosition(rightWheel.transform.up * antiRollForce, rightWheel.transform.position);`
       - 前軸(`!axleInfo.rearWheel`)には `_frontAntiRollStiffness`、後軸(`axleInfo.rearWheel`)には `_rearAntiRollStiffness` を渡す(※後輪への適用漏れは⑤点検のコードレビューでも必ず確認する)。

### 3-5. `GripController`(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/GripController.cs`
- 追加する非シリアライズフィールド(規約1に従い、既存の `[Header("表示用")]` より**上**に配置)と受け取りメソッド:
  - `private bool _enableFrictionCircle = false;`
  - `private float _frictionCircleStrength = 0.70f;`
  - `private float _frictionCircleMinRemain = 0.30f;`
  - `public void SetFrictionCircleSettings(bool enabled, float strength, float minRemain)`:
    - `_enableFrictionCircle = enabled;`
    - `_frictionCircleStrength = Mathf.Clamp01(strength);`
    - `_frictionCircleMinRemain = Mathf.Clamp(minRemain, 0.1f, 1.0f);`
- 処理の流れ(`GripStep` 内、`TryGetSurface` で路面が引けたとき):
  - 既存の基準計算で `forwardGrip` / `sidewaysGrip` を求める。
  - `_enableFrictionCircle && _frictionCircleStrength > 0f` のとき、接地ヒット `hit` の縦・横スリップから Kamm 摩擦円の楕円補正を掛ける(private メソッド `ApplyFrictionCircle(WheelHit hit, ref float forwardGrip, ref float sidewaysGrip, float minimumGrip)`):
    - `float forwardExtremum = Mathf.Max(0.05f, _setting.ForwardExtremumSlip);`
    - `float sidewaysExtremum = Mathf.Max(0.05f, _setting.SidewaysExtremumSlip);`
    - `float forwardUsage = Mathf.Clamp01(Mathf.Abs(hit.forwardSlip) / forwardExtremum);`
    - `float sidewaysUsage = Mathf.Clamp01(Mathf.Abs(hit.sidewaysSlip) / sidewaysExtremum);`
    - `float lateralRemain = Mathf.Max(_frictionCircleMinRemain, Mathf.Sqrt(Mathf.Max(0f, 1f - forwardUsage * forwardUsage)));`
    - `float longitudinalRemain = Mathf.Max(_frictionCircleMinRemain, Mathf.Sqrt(Mathf.Max(0f, 1f - sidewaysUsage * sidewaysUsage)));`
    - `float sidewaysFactor = Mathf.Lerp(1.0f, lateralRemain, _frictionCircleStrength);`
    - `float forwardFactor = Mathf.Lerp(1.0f, longitudinalRemain, _frictionCircleStrength);`
    - `forwardGrip = Mathf.Max(minimumGrip, forwardGrip * forwardFactor);`
    - `sidewaysGrip = Mathf.Max(minimumGrip, sidewaysGrip * sidewaysFactor);`
  - 表に無いタグの路面(既に `MinimumGrip` 固定)には掛けず、そのまま `MinimumGrip` を維持する。
  - 計算後の `forwardGrip` / `sidewaysGrip` を `ApplyWheelFriction` と表示用配列 `_forwardGrip` / `_sidewaysGrip` に渡す。

### 3-6. 未設定・途中 return・異常値時の安全追跡表(コード規約10 & 点検項目3)

| 発生経路 | あとで使われる変数 | 使う場所 | 値が入るか / どう動くか |
|---|---|---|---|
| `CarController.Awake` で `_setting == null` (`return`) | `_active*`, `_frontAntiRollStiffness` 等, `_wheels`, `_speedKmh` | `Start`, `Update`, `FixedUpdate`, `PVehicleInfoHUD` | `Update` は `_setting != null` で LiveUpdate をスキップし `_speedKmh` のみ更新。`FixedUpdate` は先頭ガードで即 return し S005 処理へ進まない。`PVehicleInfoHUD` は既存どおり安全 |
| `CarController` で `_devTuning == null` | `_active*`, `GripController._enableFrictionCircle` 等 | `ApplyVehicleSettings`, `Update`, `FixedUpdate`, `GripStep` | `ApplyVehicleSettings` の `else` で明示的にアンチロール ON・アッカーマン ON(`1.0f`)・車速ステア OFF・摩擦円 OFF(`0f`, `0.3f`)が入る。エラーなし |
| `CarController` で `_rb == null` / `_driveTrain == null` / `_gripController == null` | 各参照 | `ApplyVehicleSettings`, `Update`, `FixedUpdate` | `Awake` でエラー1回。車速ステア・`ApplyAntiRollBar` は `_rb != null` ガード、`_driveTrain == null` は `FixedUpdate` 先頭停止、`_gripController == null` はガードでスキップ |
| `CarController` で `_axleInfos` 空 / 要素 null / 片輪 null | `axleInfo`, `leftWheel`, `rightWheel` | `ApplyVehicleSettings`, `FixedUpdate`, `ApplyAntiRollBar` | 空/null は先頭停止、要素 null は `continue`、操舵は片輪ごとの null チェック維持、`ApplyAntiRollBar` は先頭ガードでスキップ |
| `VehicleRuntimeSetting(null)` (`return`) | `_frontAntiRollStiffness`, `_rearAntiRollStiffness`, `_wheelbase`, `_frontTrack` | `ApplyVehicleSettings`, `FixedUpdate` | 剛性 `0f`、寸法 `0f` → アンチロール・アッカーマンとも安全ガードで回避 |
| `WheelCollider.suspensionDistance <= 0.001f` | `extension` | `GetWheelExtension` | `Mathf.Max(0f, wheel.suspensionDistance)` を返して 0 除算・異常値を防止 |
| `centerAngleDeg ≈ 0` / `tanAngle <= 0.0001f` / `_wheelbase <= 0.1f` / `_frontTrack <= 0.1f` | `leftAngleDeg`, `rightAngleDeg` | `CalculateAckermannAngles` | 平行舵角 `centerAngleDeg` を返して 0 除算・異常角を防止 |
| `_steerLimitMaxSpeedKmh <= _steerLimitStartSpeedKmh` | `maxSpeed` | `FixedUpdate` | `Mathf.Max(start + 1f, max)` で逆転・0幅を防止 |
| `ForwardExtremumSlip` / `SidewaysExtremumSlip <= 0` | `forwardExtremum`, `sidewaysExtremum` | `ApplyFrictionCircle` | `Mathf.Max(0.05f, ...)` で 0 除算を防止 |

## 4. 数値(8代目ミニカ基準初期値・C# `float` 検算済み)

点検合格後に指示役が Unity CLI で `TestVehicleSO.asset` と `DevVehicleTuning.asset` へ設定する値:

| 名前 | 値 | 単位 | 置き場所 | メモ |
|---|---|---|---|---|
| `_frontAntiRollRatio` / `_rearAntiRollRatio` | `0.35` / `0.25` | 比率 | `TestVehicleSO.asset` | 算出剛性: 前 ≈ `5,376 N/m`、後 ≈ `2,832 N/m` |
| `_enableAntiRollBar` / `_globalAntiRollMultiplier` | `true` / `1.0` | bool / 倍 | `DevVehicleTuning.asset` | アンチロールバー ON・等倍 |
| `_enableFrictionCircle` / `_frictionCircleStrength` / `_frictionCircleMinRemain` | `true` / `0.70` / `0.30` | bool / 比率 / 比率 | `DevVehicleTuning.asset` | フルブレーキ時横グリップ約 `51%`(乾・安タイヤで `0.8` → 最小 `0.408`) |
| `_enableAckermann` / `_ackermannFactor` | `true` / `1.0` | bool / 比率 | `DevVehicleTuning.asset` | 右フルロック(`37.26°`)時: 左(外) ≈ `32.1°`、右(内) ≈ `44.0°` |
| `_enableSpeedSensitiveSteer` / `_steerLimitStartSpeedKmh` / `_steerLimitMaxSpeedKmh` / `_highSpeedSteerRatio` | `true` / `20` / `100` / `0.25` | bool / km/h / km/h / 比率 | `DevVehicleTuning.asset` | 20km/h以下: `37.3°`、60km/h: `23.3°`、100km/h以上: `9.3°` |

## 5. 触ってよいファイル

- 変える:
  - `Assets/_Project/Datas/DevVehicleTuningSO.cs`
  - `Assets/_Project/Datas/VehicleSettingSO.cs`
  - `Assets/_Project/Scripts/Vehicle/VehicleRuntimeSetting.cs`
  - `Assets/_Project/Scripts/Vehicle/CarController.cs`
  - `Assets/_Project/Scripts/Vehicle/GripController.cs`
- 新しく作る: なし
- 上記以外は変えない(`EngineModel.cs`、`DriveTrainModel.cs`、`VehicleTuningController.cs`、`VehicleFollowCamera.cs`、`Prototype/` 配下、シーンやアセットは触らない)。

## 6. Unity での設定内容(点検合格後に指示役が CLI で実施)

1. `Assets/_Project/Datas/VehicleDatas/TestVehicleSO.asset` に `_frontAntiRollRatio = 0.35`、`_rearAntiRollRatio = 0.25` を設定する。
2. `Assets/_Project/Datas/DevVehicleTuning.asset` に 4節の新規 **11項目** を設定し、保存する。
3. シーン構造の変更はなし(`VehicleTest.unity` の既存割り当てをそのまま使用)。

## 7. 受け入れ条件

Unity の `VehicleTest` シーン(`TestCourse_v01`)で確かめる項目(ノーマル基準状態＋`DevVehicleTuning.asset` 割り当て済み)。全部「はい」なら完成。

- [ ] コンパイルエラーと警告がない(`unity recompile` でエラー0・警告0)
- [ ] 停車状態でハンドルを右へフルロックしたとき、`CarController` 表示用（`_displayLeftSteerAngle` ≈ `32.1`、`_displayRightSteerAngle` ≈ `44.0`）と、実舵角が反映される `Visual_FL` の `Transform > Rotation > Y` が約 **`32.1°`** になっている
- [ ] 停車状態でハンドルを左へフルロックしたとき、`_displayLeftSteerAngle` ≈ `-44.0`、`_displayRightSteerAngle` ≈ `-32.1`、かつ `Visual_FL` の `Transform > Rotation > Y` が約 **`-44.0°`**(316°表記含む)になっている
- [ ] Play 中に `DevVehicleTuning.asset` の `_enableAckermann` を OFF にすると、右フルロック時に `_displayLeftSteerAngle`・`_displayRightSteerAngle` および `Visual_FL` の `Transform > Rotation > Y` が約 **`37.3°`** で揃う(確認後 ON に戻す)
- [ ] 停車〜20 km/h 以下では `_displayEffectiveMaxSteerAngle` が約 **`37.3°`**、メインストレートで 60 km/h まで加速すると約 **`23.3°`** 付近まで下がり、その状態で右へ切っても `Visual_FL` の実舵角が停車時（約 `32.1°`）より小さく制限される
- [ ] Play 中に `DevVehicleTuning.asset` の `_enableSpeedSensitiveSteer` を OFF にすると、60 km/h でも `_displayEffectiveMaxSteerAngle` が約 **`37.3°`** のままになる(確認後 ON に戻す)
- [ ] 60 km/h 程度からフルブレーキ(`Left Shift`)を踏みながらハンドルを切ったとき、`Collider_FL` の `Sideways Friction > Stiffness` および `GripController` の `_sidewaysGrip` が通常の `0.8` より低く（最小 `0.408` 付近まで）低下する
- [ ] コーナーを旋回して横スリップが出ている状態で、`Collider_FL` の `Forward Friction > Stiffness` も `0.8` より下がり、Play 中に `_frictionCircleStrength` を `0`（または `_enableFrictionCircle` を OFF）にするとフルブレーキ中・旋回中とも `0.8` のまま落ちなくなる(確認後 ON / `0.70` に戻す)
- [ ] 第1コーナーや S字を曲がるとき、Play 中に `_enableAntiRollBar` を OFF にすると ON より車体のロール(`TestVehicle_NewCarCon` の `Transform > Rotation > Z`)が大きくなり、`_globalAntiRollMultiplier` を `1.0` → `2.5` に上げるとさらにロールが抑えられる(確認後 ON / `1.0` に戻す。なお後輪アンチロール適用は⑤点検のコードレビューでも必ず確認する)
- [ ] Play 中に `DevVehicleTuning.asset` の `_enableLiveUpdate` を `false` にした状態で `_enableAckermann` や `_enableSpeedSensitiveSteer` を切り替えても反映されず、`true` に戻すと反映される

## 8. 対象外

- 基準挙動 v0.1 の最終的な数値詰め(S005 完了後に `DevVehicleTuning.asset` と S002 パーツ数値を実際にコースを走りながら最終仕上げする)
- サスペンションの幾何学変化(キャンバー・キャスター・トーの動的変化)
- `WheelCollider` の廃止・フル自作物理への移行

## 9. 未決定

- なし(2026-12-25 にユーザーから「案1・2段階・おすすめで」承認済み。コールドリードで見つかったアンチロール次元・受け入れ条件の実舵角確認等もすべて 3〜7節へ反映して解消)
