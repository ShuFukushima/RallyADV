# S003 AT シフトダウン判定の改善

- 状態: 確定
- 根拠の決定: AT シフトダウン(S003)はエンジン RPM または車輪側換算 RPM のどちらかが閾値以下なら落とす方式にする(2026-12-15、Notion 未反映・全文は作業フォルダ `docs/notion-decisions.md`、DEC-43 の拡張)
- 作成日: 2026-12-15(確定日: 2026-12-15)

## 1. 起きてほしいこと

- ユーザーの報告(2026-12-15、柊生):
  - 「前回チューニングの調整の際に見えた問題ですが、チューニングを適用した状態（現在ある仮SO）で走ると、ずーっとハンドルを切っていると速度が20㎞代まで落ちるのに、回転数が落ちていないのかギアが5から下がらない、という問題がありました。」
- AT で走行中に旋回や減速で車速が落ちたとき、クラッチの滑りなどでエンジン回転数が下がりきっていなくても、車速(車輪の回転)に合わせてギアがシフトダウンするようにしたい。

## 2. 選んだ案と理由

- 選んだ案: `DriveTrainModel` の AT シフトダウン判定を、従来の「エンジン RPM ≦ シフトダウン回転数」だけでなく、「エンジン RPM ≦ シフトダウン回転数 **または** 車輪側換算 RPM(`_engineRPMFromWheel`) ≦ シフトダウン回転数」でギアを落とす方式にする。あわせて、低速域での誤シフトアップや 1速⇔2速のハンチングを防ぐため、AT シフトアップは「シフトアップ先のギア(`_nowGear + 1`)での車輪側換算 RPM がシフトダウン回転数より大きいとき」だけ許可し、シフトダウン判定をシフトアップ判定より先に評価する。
- 理由: 案B(数値調整とあわせて AT のシフトダウン判定もコード修正する)を AI 実装で対応することにした。「ATシフトダウンはあなたのおすすめ通りでOKです。」(2026-12-15、柊生)。半クラでエンジン回転が浮いていても待機時間ごとに車速低下に合わせてギアが落ちやすくなり、既存の `CarController → DriveTrainModel → EngineModel` の一本道構造(DEC-37)も保てるため。

## 3. 作るもの

### DriveTrainModel(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/DriveTrainModel.cs`
  - ※`VehicleTest.unity` シーン上では `TestVehicle_NewCarCon` ではなく、シーン直下の別 GameObject **`DriveTrainTest`** に付いている(`TestVehicle_NewCarCon` の `CarController._driveTrain` が参照)。
- 役割: クラッチ・ギア・ファイナル・AT/MT 変速および車輪側トルクの計算を行うモデル。
- 持つ値: 既存フィールドをそのまま使う(新規フィールド追加なし。既存の `public enum Transmission { AT, MT }` も変更しない)。
  - `_wheelRPM` (`float`, RPM): `CarController` から受け取る駆動輪の平均回転数
  - `_gearsRatio` (`float[]`, ギア比): 0番が後進、1番〜が前進
  - `_nowGear` (`int`, ギア番号): 現在のギア(シーン上の `DriveTrainTest` では初期値 `1`)
  - `_finalRatio` (`float`): ファイナル比
  - `_engineRPMFromWheel` (`float`, RPM): 車輪回転数から逆算したエンジン側相当 RPM
  - `_engineRPM` (`float`, RPM): `EngineModel` から取得した現在のエンジン回転数
  - `_atShiftUpRPM` (`float`, RPM): AT シフトアップ判定回転数(`TestVehicleSO` では `6000`)
  - `_atShiftDownRPM` (`float`, RPM): AT シフトダウン判定回転数(`TestVehicleSO` では `2500`)
  - `_shiftWaitTime` (`float`, 秒): シフトチェンジ後の待機時間(`TestVehicleSO` では `0.5`)
  - `_onShiftTime` (`float`, 秒): 前回シフトからの経過時間
  - `_transmission` (`Transmission`): `AT` または `MT`
  - `_engine` (`EngineModel`): 参照するエンジンモデル(シーン上の `EngineTest` を参照)
- 外に見せるもの(既存の公開 API は変更しない):
  - `public int CurrentGear => _nowGear;` (`PVehicleInfoHUD` 等から参照)
  - `public float DriveTrainStep(float loadWheelRPM, float throttleInput)` (`CarController.FixedUpdate` から呼ばれる)
  - `public void SetSetting(VehicleRuntimeSetting scriptableObject)` (`CarController.Awake` から呼ばれる)
  - `public void ShiftUp()` / `public void ShiftDown()` (`CarController.Update` から呼ばれる)
- 処理の流れ:
  1. `Awake()` で `_engine` が未割り当て(`null`)なら `Debug.LogError("DriveTrainModelにEngineModelが設定されていません")` を1回だけ出す。`Awake` の途中に `return` は置かない。
     - 未設定・途中 `return` 時の後続挙動表:
       | 発生経路 | あとで使われる変数 | 使う場所 | 値が入るか / どう動くか |
       |---|---|---|---|
       | `Awake` で `_engine == null` | `_engine` | `SetSetting` / `DriveTrainStep` | `null` のまま。`SetSetting` では `_engine != null` のときのみ転送し、`DriveTrainStep` では毎フレームのログスパムを避けるため `Debug.LogError` を出さず静かに `0f` を返す |
       | 同上 | `_wheelTorque` 等の表示用フィールド | Inspector 表示のみ | `DriveTrainStep` が先頭で `0f` を返すため更新されない(例外なし) |
       | `SetSetting(null)` で途中 `return` | `_setting`、各設定フィールド、`EngineModel` 側設定 | `DriveTrainStep` / `ShiftUp` | エラーログを1回出して `return`。既存シーンの保存値がある場合はその値で動き、`_gearsRatio` が空なら下のガードで安全終了する |
       | `_gearsRatio == null` または長さ 0 | `_gearsRatio` | `DriveTrainStep` / `ShiftUp` | `DriveTrainStep` は `0f` を返して終了、`ShiftUp` は何もせず `return` |
       | `_nowGear` が配列範囲外 | `_nowGear` | `DriveTrainStep` | `Mathf.Clamp(_nowGear, 0, _gearsRatio.Length - 1)` で安全圏に収める |
  2. `SetSetting(VehicleRuntimeSetting scriptableObject)`:
     - 引数が `null` なら `Debug.LogError("DriveTrainModelにVehicleRuntimeSettingが設定されていません")` を出して `return`。
     - `GearsRatio` が `null` の場合は空配列 `new float[0]` にし、値があればコピーする。
     - 既存どおり各フィールドをコピーする。
     - `_engine != null` のとき `_engine.SetSetting(_setting)` を呼ぶ(`_engine == null` のときは `Awake` でエラーを出すためここでは呼び出しをスキップする)。
  3. `DriveTrainStep(float loadWheelRPM, float throttleInput)`:
     - `_engine == null` または `_gearsRatio == null || _gearsRatio.Length == 0` の場合は、`Debug.LogError` は出さず静かに `0f` を返して終了する。
     - `_nowGear = Mathf.Clamp(_nowGear, 0, _gearsRatio.Length - 1);` で配列範囲外を防ぐ。
     - `_engineRPM = _engine.EngineRPM;` と `_wheelRPM = loadWheelRPM;` を **AT 変速判定より先に** 更新する。
     - 現在のギアでの車輪側換算 RPM を **AT 変速判定より先に** 計算する:
       `_engineRPMFromWheel = _wheelRPM * _gearsRatio[_nowGear] * _finalRatio;`
     - `_transmission == Transmission.AT` のとき、変速判定を行う:
       - `_onShiftTime += Time.deltaTime;`
       - 待機時間経過(`_onShiftTime >= _shiftWaitTime`)している場合、**シフトダウンを先に判定し、`else if` でシフトアップを判定する**:
         - **シフトダウン**: `(_engineRPM <= _atShiftDownRPM || _engineRPMFromWheel <= _atShiftDownRPM) && (_nowGear > 1)`
           → `_nowGear--`、`_onShiftTime = 0f`
         - **シフトアップ**: `(_nowGear < _gearsRatio.Length - 1) && (_nowGear != 0)` のとき、シフトアップ先ギアでの車輪側換算 RPM `nextGearRPMFromWheel = _wheelRPM * _gearsRatio[_nowGear + 1] * _finalRatio` を求め、`(_engineRPM >= _atShiftUpRPM) && (nextGearRPMFromWheel > _atShiftDownRPM)` を満たせば
           → `_nowGear++`、`_onShiftTime = 0f`
       - ギアが変化した場合は、新しい `_nowGear` で `_engineRPMFromWheel = _wheelRPM * _gearsRatio[_nowGear] * _finalRatio;` を再計算し、後続のクラッチ計算に最新ギア比を反映する(※この再計算漏れは Play 目視では検知しにくいため、⑤点検のコードレビューで必ず確認する)。
     - 以降の回転差 `_rotateDiff`・クラッチトルク `_currentClutchTorque`・`_clutchConnectRate`・`_engine.EngineStep(...)`・`_wheelTorque` の計算は既存どおり行う。
  4. `ShiftUp()`:
     - `_transmission != Transmission.MT` または `_gearsRatio == null || _gearsRatio.Length == 0` なら `return`。
     - 以降は既存どおり `_nowGear < _gearsRatio.Length - 1` なら `_nowGear++`。
  5. `ShiftDown()`:
     - 既存どおり変更なし(`_transmission != Transmission.MT` なら `return`、`_nowGear > 1` なら `_nowGear--`)。

## 4. 数値

今回の仕様書では既存アセットの数値は変更しない(まずコード修正単体で、従来の仮数値のまま再現していた「5速張り付き」が解消されることを確かめる)。

| 名前 | 値 | 単位 | 置き場所 | メモ |
|---|---|---|---|---|
| `_atShiftUpRPM` | 6000 | RPM | `Assets/_Project/Datas/VehicleDatas/TestVehicleSO.asset` | 既存値(変更なし) |
| `_atShiftDownRPM` | 2500 | RPM | `Assets/_Project/Datas/VehicleDatas/TestVehicleSO.asset` | 既存値(変更なし)。2速→1速の境界は車速約 `24.1 km/h` |
| `_shiftWaitTime` | 0.5 | 秒 | `Assets/_Project/Datas/VehicleDatas/TestVehicleSO.asset` | 既存値(変更なし) |
| `_gearsRatio` | `[3.5, 3.538, 2.052, 1.392, 0.97, 0.81]` | 倍 | `Assets/_Project/Datas/VehicleDatas/TestVehicleSO.asset` | 既存値(0=R, 1〜5=前進) |
| `_finalRatio` | 5.2 | 倍 | `Assets/_Project/Datas/VehicleDatas/TestVehicleSO.asset` | 既存値(変更なし) |

## 5. 触ってよいファイル

- 変える: `Assets/_Project/Scripts/Vehicle/DriveTrainModel.cs`
- 新しく作る: なし
- 上記以外は変えない。

## 6. Unity での設定内容(点検合格後に指示役が CLI で実施)

- 新規アセット作成やシーン構造の変更はなし。
- Play 確認のため、再現テスト用の装着パーツとして `TestVehicle_NewCarCon` の `VehicleTuningController._equippedParts` に次の5パーツを CLI で設定してシーン保存する(確認完了後、基準挙動 v0.1 の調整へそのまま進む):
  1. `Assets/_Project/Datas/TuningParts/Part_AirIntake_Sports.asset`
  2. `Assets/_Project/Datas/TuningParts/Part_Brake_Sports.asset`
  3. `Assets/_Project/Datas/TuningParts/Part_Suspension_Sports.asset`
  4. `Assets/_Project/Datas/TuningParts/Part_Tire_HighGrip.asset`
  5. `Assets/_Project/Datas/TuningParts/Part_WeightReduction_Stage1.asset`

## 7. 受け入れ条件

Unity の `VehicleTest` シーン(`TestCourse_v01`)で確かめる項目(6節の5パーツを装着した状態で確認)。全部「はい」なら完成。

- [ ] コンパイルエラーと警告がない(`unity recompile` でエラー0・警告0)
- [ ] Play 中に Hierarchy の `EngineTest` にある `EngineModel` の Inspector で、`_revLimitRPM` が `7500`(基準 `7000` + 吸気パーツ `+500`)になっている(`SetSetting` が `EngineModel` へ渡っている確認)
- [ ] メインストレートで 5速まで加速したあと、ハンドルを切り続けて車速が `24 km/h` 以下まで落ちたとき、HUD の `now gear` と `DriveTrainTest`(`DriveTrainModel`)の Inspector 上の `_nowGear` が 5 から順に下がる(25〜29 km/h では 2速まで、24 km/h 以下で 1速まで)
- [ ] 5速からブレーキ(`Left Shift`)で急減速したとき、約 `0.5秒` ごとに段階的にギアが下がる
- [ ] 減速して完全に停止しても、AT のままではギアが 1速未満(0=後進)に落ちない
- [ ] 停止状態からブレーキ(`Left Shift`)またはサイドブレーキ(`Space`)を踏んだままアクセル全開にしてエンジン回転を `6000 RPM` 以上に上げても(車輪がほぼ止まっている状態)、ギアが 1速のまま 2速へ上がらない
- [ ] 停止状態からメインストレートを通常通りアクセル全開で加速したとき、1→2→3→4→5 へスムーズにシフトアップする
- [ ] 上の通常加速の途中で、1速⇔2速のパカパカ切り替わり(ハンチング)が起きない
- [ ] `DriveTrainTest`(`DriveTrainModel`)の Inspector で `_transmission` を `MT` に変えて Play したとき、加速・減速しても自動でギアが変わらない
- [ ] 上の `MT` 状態で、手動シフトキー(`↑` / `↓`)を押したときだけギアが上下する

## 8. 対象外

- クラッチ係数・最大クラッチトルク・完全接続 RPM・ブレーキトルク・最大舵角・タイヤ/路面グリップ等の数値調整(S003 完了後、第6週の本題「基準挙動 v0.1 の調整」で実施する)
- 後進(ギア 0)の回転向きやバック走行の仕様変更
- 車速(`SpeedKmh`)ベースでの変速判定や、タイヤロック検知・駆動輪空転検知の追加
- `Transmission` enum の定義変更

## 9. 未決定

- なし(2026-12-15 にユーザーからおすすめ案で承認済み。コールドリードで見つかった詳細3点も 3節・6節・7節へ反映して解消)

## 10. Play 確認後の改訂(案1: 車体速度ベースの AT 変速判定へ分離)

Play 確認(2026-12-16)の結果、FF(前輪駆動)車でサイドブレーキ(`Space`、後輪のみ制動)を踏んだままアクセル全開にすると前輪が空転して誤シフトアップし、また旋回中も前輪空転により `_wheelRPM` が高いまま張り付いて 5速から下がらないことが判明した(旋回を止めてグリップが回復すると正常にシフトダウンした)。

そこで、クラッチ物理計算には引き続き駆動輪の回転数(`_wheelRPM` → `_engineRPMFromWheel`)を使いつつ、**AT のシフトアップ／シフトダウン判定の車輪側回転数には車体の実前進速度から換算した回転数(`_engineRPMFromSpeed`)を使う**形へ改訂する(2026-12-16、ユーザー承認)。

- 追加で変えるファイル: `Assets/_Project/Scripts/Vehicle/CarController.cs`、`Assets/_Project/Scripts/Vehicle/DriveTrainModel.cs`
- `CarController.FixedUpdate`:
  - 車体の前進方向速度(m/s)を `float forwardSpeedMs = _rb != null ? Mathf.Max(0f, Vector3.Dot(_rb.linearVelocity, transform.forward)) : 0f;` で求め、`_driveTrain.DriveTrainStep(_driveWheelRPMAve, _throttleInput, forwardSpeedMs)` に渡す。
- `DriveTrainModel`:
  - フィールド追加: `_wheelRadius` (`float`, m, 初期値 `0.273f`)、`_engineRPMFromSpeed` (`float`, RPM, 表示用)。
  - `SetSetting`: `_wheelRadius = _setting.WheelRadius;` をコピーする。
  - `DriveTrainStep(float loadWheelRPM, float throttleInput, float vehicleSpeedMs)`:
    - `speedBasedWheelRPM = _wheelRadius > 0f ? (Mathf.Max(0f, vehicleSpeedMs) / (2f * Mathf.PI * _wheelRadius)) * 60f : 0f;`
    - `_engineRPMFromSpeed = speedBasedWheelRPM * _gearsRatio[_nowGear] * _finalRatio;`
    - AT シフトダウン判定: `(_engineRPM <= _atShiftDownRPM || _engineRPMFromSpeed <= _atShiftDownRPM) && (_nowGear > 1)`
    - AT シフトアップ判定: `nextGearRPMFromSpeed = speedBasedWheelRPM * _gearsRatio[_nowGear + 1] * _finalRatio;` を求め、`(_engineRPM >= _atShiftUpRPM) && (nextGearRPMFromSpeed > _atShiftDownRPM)`
    - ギア変化後は `_engineRPMFromSpeed` を新ギア比で更新し、そのあとクラッチ物理用の `_engineRPMFromWheel = _wheelRPM * _gearsRatio[_nowGear] * _finalRatio;` を計算する。

