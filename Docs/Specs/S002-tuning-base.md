# S002 チューニング基盤

- 状態: 確定
- 根拠の決定: DEC-66 チューニング基盤(S002)は汎用パーツ(ScriptableObject)を実行時に現在性能へ合算する方式にし、過給器物理は別題材に分ける(2026-11-18)
- 作成日: 2026-11-18

## 1. 起きてほしいこと

ユーザーの元の言葉(2026-11-18):
- 「エンジン、サスペンション、ブレーキ、軽量化などですが、その中でさらに細分化する感じです。例えばエンジンであれば、ターボ装着（高回転～低回転）、スーパーチャージャー装着、エアクリーナー、ハイコンプピストンなどなど…サスペンションも単に硬さ調整ではなく、最初はスポーツサスペンション、次に車高調や自由に高さ・硬さなどを調整できる奴みたいに、１つの強化だけでなくさらに細分化されるイメージです。…とりあえずグランツーリスモ7のチューニングイメージです」
- 「データの差し替えや付けたしだけでできる形にしたいです」
- 過給器物理との分け方について: 「案Aで分けましょう」

上記をもとにした S002 の内容:
- 吸気・サスペンション・ブレーキ・軽量化・タイヤといったカテゴリの中で段階や種類の違うパーツを用意し、組み合わせて装着すると車両性能が変わる。
- パーツごとに専用の判定(`if` 文)を物理処理へ書かず、複数パーツの効果を1つの現在性能へまとめて車に反映する。
- 新しいパーツや新しいカテゴリ(枠)を増やすとき、基本はデータ(アセット)の作成と差し替えだけで増やせる(ただしアセットだけで足せるのはタイヤ差し替えと性能17項目(`VehicleSettingSO` の40項目のうち16項目＋出力倍率)の範囲に限られ、新しい項目や計算式を足すときは C# の変更が要る)。
- Play 前に Inspector で装着パーツを差し替えて、数値と走りの差を確かめられる(UI は作らない)。
- 将来の「車高調やギア比などの自由調整」と「過給器(ターボ・スーパーチャージャー)の物理(S003 予定)」を後から足せる構造にする。

## 2. 選んだ案と理由

- 選んだ案: 汎用パーツ(`TuningPartSO`)と枠(`PartSlotSO`)を `ScriptableObject` で持ち、`VehicleTuningController` が基準車両データ(`VehicleSettingSO`)から実行時だけの現在性能(`VehicleRuntimeSetting`)を合算して `CarController` たちへ渡す。選択中のタイヤ(`TireDataSO`)もここで `GripController` へ渡す。
- 理由: 「データの差し替えや付けたしだけでできる形にしたいです」(2026-11-18 ユーザー。案1に対し「案1でOKです」)。パーツを増やすたびに C# コードを書かずに済み、物理処理へパーツごとの分岐を書かずに済むため。

## 3. 作るもの

全体の流れ:
1. `CarController.Awake()` が `_tuningController.BuildRuntimeSetting(_setting)` を呼ぶ。
2. `VehicleTuningController` が基準の `VehicleSettingSO` を複製して `VehicleRuntimeSetting` を作り、装着パーツの効果を合算し、表示用フィールドを更新して返す。
3. `CarController` は返ってきた現在性能を自分自身・`DriveTrainModel`・`EngineModel`・`GripController` へ渡す。タイヤパーツが付いていれば `GripController.SetTire(...)` でタイヤも渡す。

### PartSlotSO(新規)

- 置き場所: `Assets/_Project/Datas/PartSlotSO.cs`
- 役割: パーツを付ける「枠(カテゴリ)」1種類を表す `ScriptableObject`。同じ枠のパーツは1つだけ有効にするために使う。
- 持つ値(Inspector で入れる):
  - `_slotName`(string): 枠の表示名(例: 「タイヤ」「吸気」「サスペンション」「ブレーキ」「軽量化」)。`[Tooltip]` 付き。
- 外に見せるもの:
  - `public string SlotName => _slotName;`
- 属性: `[CreateAssetMenu(fileName = "PartSlot", menuName = "ScriptableObjects/PartSlot")]`

### TuningPartSO(新規)

- 置き場所: `Assets/_Project/Datas/TuningPartSO.cs`
- 役割: チューニングパーツ1個のデータを持つ `ScriptableObject`。同じファイル内に列挙型と変更項目の組を定義する。
- 同じファイル(トップレベル)に定義する型:
  - `public enum VehicleStatType`: 変更できる性能項目の種類。Unity は列挙型を番号でアセットに保存するため、**各項目に番号を明示し(`Mass = 0, MaxBrakeTorque = 1, ...`)、将来新しい項目を足すときは必ず末尾に足して既存番号を変えない**ことをコードのコメントにも書く。
    `Mass = 0`, `MaxBrakeTorque = 1`, `MaxSideBrakeTorque = 2`, `MaxSteeringAngle = 3`, `Spring = 4`, `Damper = 5`, `SuspensionDistance = 6`, `TargetPosition = 7`, `ForwardStiffness = 8`, `SidewaysStiffness = 9`, `EngineTorqueMultiplier = 10`, `RevLimitRPM = 11`, `MomentOfInertia = 12`, `BaseInternalResistance = 13`, `FinalRatio = 14`, `TransmissionEfficiency = 15`, `MaxClutchTorque = 16`
  - `public enum ModifierType`: 変更のしかた。同じくアセットに番号で保存されるため、番号を固定し、増やすときは末尾に足す(`Add = 0`, `Multiply = 1`)。
  - `[System.Serializable] public class StatModifier`: 1行分の性能変化。フィールドは規約1のとおり `[SerializeField] private` + `[Tooltip]` とし、名前と型は `_statType`(`VehicleStatType`)・`_modifierType`(`ModifierType`)・`_value`(`float`)にする。外からは読み取り専用プロパティ(`StatType`, `ModifierType`, `Value`)で公開する。
- 持つ値(Inspector で入れる):
  - `_partName`(string): パーツの表示名(空ならアセットの `.name` を使う)。
  - `_slot`(PartSlotSO): このパーツが付く枠。
  - `_modifiers`(List<StatModifier>): このパーツで変わる性能項目と値の一覧(`= new List<StatModifier>()` で初期化する)。
  - `_tireData`(TireDataSO): タイヤ枠のパーツで使うタイヤデータ(タイヤ以外は未割り当てのまま)。
- 外に見せるもの:
  - `public string PartName => string.IsNullOrEmpty(_partName) ? name : _partName;`
  - `public PartSlotSO Slot => _slot;`
  - `public IReadOnlyList<StatModifier> Modifiers => _modifiers;`
  - `public TireDataSO TireData => _tireData;`
- 属性: `[CreateAssetMenu(fileName = "TuningPart", menuName = "ScriptableObjects/TuningPart")]`

### VehicleRuntimeSetting(新規・純粋 C# クラス)

- 置き場所: `Assets/_Project/Scripts/Vehicle/VehicleRuntimeSetting.cs`
- 役割: 元の `VehicleSettingSO` アセットを書き換えずに、基準値＋パーツ合算後の「今回の実行時だけの車両性能」を保持するクラス(`MonoBehaviour` ではない)。
- 持つ値:
  - `VehicleSettingSO` が公開しているすべての車両・WheelCollider・エンジン・ドライブトレインの現在値(配列 `AxleMotor`, `AxleSteering`, `GearsRatio` と `TorqueCurve` は元アセットを汚さないよう新しく複製して持つ。`TorqueCurve` が null でなければ `new AnimationCurve(baseSetting.TorqueCurve.keys)` と `preWrapMode` / `postWrapMode` を引き継ぐ)。
  - `EngineTorqueMultiplier`(float、初期値 `1.0f`): エンジン発生トルクの倍率。
- 外に見せるもの:
  - `private` フィールド(Inspector に出さないため `[SerializeField]` は付けず、規約1のとおり `/// <summary>` を付ける)と読み取り専用プロパティ(`public ... => _...;`、公開側の書き方は `VehicleSettingSO` に合わせる)で、`VehicleSettingSO` と同じ名前のプロパティすべて ＋ `public float EngineTorqueMultiplier => _engineTorqueMultiplier;` を公開する。
  - コンストラクタ `public VehicleRuntimeSetting(VehicleSettingSO baseSetting)`: 基準値をコピーし、`EngineTorqueMultiplier` を `1.0f` で初期化する。
  - `public void ApplyModifiers(IReadOnlyList<StatModifier> allModifiers)`: 有効な全パーツの `StatModifier` を合算し、最後に各項目へ下限・上限の安全ガードを掛けて確定する(`allModifiers == null` なら何もしない。リスト内の `null` 要素はスキップする)。
- 計算の流れ(`ApplyModifiers`):
  1. 計算の順番で結果が変わらないように、項目(`VehicleStatType`)ごとに **乗算(`Multiply`)の積** と **加算(`Add`)の和** をそれぞれ集計する(乗算の初期値は `1.0f`、加算の初期値は `0.0f`)。
  2. 最終値 = `基準値 * 乗算の積 + 加算の和` として各プロパティを更新する(`EngineTorqueMultiplier` は基準値 `1.0f`)。
  3. 極端な値を抑えるための仮の安全ガード(クランプ)を掛ける(0 除算や負の質量などを防ぐ `MomentOfInertia`・`Mass`・`TransmissionEfficiency` 以外の境界値は仮決めであり、境界値での実走確認は未実施。第6週以降に必要に応じて見直す):
     - `Mass >= 100f`、`MaxBrakeTorque >= 0f`、`MaxSideBrakeTorque >= 0f`、`MaxSteeringAngle` は `0f〜80f`
     - `Spring >= 100f`、`Damper >= 10f`、`SuspensionDistance` は `0.01f〜1.0f`、`TargetPosition` は `0f〜1f`
     - `ForwardStiffness >= 0.1f`、`SidewaysStiffness >= 0.1f`
     - `EngineTorqueMultiplier >= 0.1f`、`RevLimitRPM >= 1000f`、`MomentOfInertia` は `0.001f〜1f`(`VehicleSettingSO`・`EngineModel` の `Range` に合わせる)、`BaseInternalResistance >= 0f`
     - `FinalRatio >= 0.1f`、`TransmissionEfficiency` は `0f〜1f`、`MaxClutchTorque >= 0f`

### VehicleTuningController(新規・MonoBehaviour)

- 置き場所: `Assets/_Project/Scripts/Vehicle/VehicleTuningController.cs`
- 役割: 装着しているパーツ一覧から `VehicleRuntimeSetting` と選択タイヤを組み立てる。将来の自由調整値もここから合算できるようにする。
- 付ける場所: `CarController` と同じ GameObject(`VehicleTest` シーンの `TestVehicle_NewCarCon`)。
- 持つ値:
  - Inspector で入れる: `_equippedParts`(List<TuningPartSO>): 現在装着しているパーツ一覧。
  - Inspector で入れない: `_selectedTire`(TireDataSO。`BuildRuntimeSetting` の中で決まったタイヤを覚える)。
  - 表示用(`[Header("表示用")]`): `_currentMass`、`_currentMaxBrakeTorque`、`_currentMaxSideBrakeTorque`、`_currentSpring`、`_currentDamper`、`_currentEngineTorqueMultiplier`、`_currentRevLimitRPM`(各 float)、`_currentTireName`(string。`_selectedTire != null` なら `_selectedTire.name`、未装着時は「基本設定のまま」)。
- 外に見せるもの:
  - `public TireDataSO SelectedTire => _selectedTire;`
  - `public VehicleRuntimeSetting BuildRuntimeSetting(VehicleSettingSO baseSetting)`: `CarController` の `Awake` から呼び出す。
- 処理の流れ(`BuildRuntimeSetting`):
  1. `baseSetting == null` なら `Debug.LogError` を出して `null` を返す。
  2. `VehicleRuntimeSetting runtimeSetting = new VehicleRuntimeSetting(baseSetting);` を作る。
  3. `_equippedParts` が `null` なら空リストとして扱い、要素がある場合は先頭から走査して、`null` 要素や `Slot == null` のパーツは**ビルド版も含めて常にスキップ(`continue`)する**。警告(`Debug.LogWarning`)の呼び出しだけを `#if UNITY_EDITOR` の中に入れる。
  4. 同じ `PartSlotSO` のパーツが複数入っていた場合は、**後ろに並んでいる方を優先(上書き)**し、`#if UNITY_EDITOR` 内でのみ `Debug.LogWarning($"同じパーツ枠が重複しています: {part.Slot.SlotName}({part.PartName})")` を出す。
  5. 有効になったパーツ群のすべての `StatModifier` を集めて `runtimeSetting.ApplyModifiers(...)` を呼ぶ(`part.Modifiers == null` のパーツと、リスト内の `null` 要素はスキップする)。
  6. 有効になったパーツのうち `TireData != null` のものがあれば `_selectedTire` に設定する(複数枠にタイヤがある場合は、`Dictionary` の反復順ではなく **`_equippedParts` の並び順で後ろにある要素を優先**する)。無ければ `_selectedTire = null`。
  7. 表示用フィールドへ最終的な数値と `_currentTireName` を書き込み、`runtimeSetting` を返す。
  - 注意: Unity の `Awake()` 実行順に依存しないよう、合算処理は自分の `Awake` ではなく `BuildRuntimeSetting` の中で行う。

### CarController(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/CarController.cs`
- 変えること:
  - `[Header("参照")]` の下に `[Tooltip("装着パーツから現在性能を組み立てるコンポーネント")] [SerializeField] private VehicleTuningController _tuningController;` を追加。
  - `Awake` の一番最初で `GetComponent` による取得(`_rb = GetComponent<Rigidbody>();` と `_input = GetComponent<VehicleInput>();`)をまとめて先に実行する(途中の `_setting == null` チェックで `return` しても `Update` で `_rb` と `_input` に値が残るようにするため。なお `if (_input == null)` のチェック位置は既存コードのまま `_driveTrain.SetSetting` の後に置き、`_driveTrain == null` チェックの追加も S002 の対象外とする)。
  - `_tuningController == null` のときは `return` せず、`Debug.LogError("CarControllerにVehicleTuningControllerが設定されていません")` を出したうえで、基準値のまま(`new VehicleRuntimeSetting(_setting)`)で初期化を最後まで続ける(`SetTire` は呼ばない)。チューニングは基準の車に上乗せする層であり、規約10の「処理を止める」の例外として扱う(2026-11-18 決定)。
  - `_tuningController != null` なら `runtimeSetting = _tuningController.BuildRuntimeSetting(_setting)` を呼んで組み立て、`_tuningController == null` なら `runtimeSetting = new VehicleRuntimeSetting(_setting)` を使う。以降の初期化(`_rb.mass`、`WheelCollider`、`_driveTrain.SetSetting(runtimeSetting)`、`_gripController.SetSetting(runtimeSetting)`)では `_setting` ではなく `runtimeSetting` を使う。
  - `_gripController != null` チェックの後ろで `_gripController.SetSetting(runtimeSetting);` に加えて、`_tuningController != null && _tuningController.SelectedTire != null` なら `_gripController.SetTire(_tuningController.SelectedTire);` を呼ぶ。
- `Awake` の途中 `return` ごとの追跡表(`CarController.cs`・`DriveTrainModel.cs`・`EngineModel.cs`・`GripController.cs`・`PVehicleInfoHUD.cs`・`VehicleTest.unity` を読んで確認済み):
  - **return 1: `_setting == null` で `return` するとき**(先頭で `_rb` と `_input` を取得した後):
    | あとで使われる変数 | 使う場所 | 値が入るか(どう動くか) |
    |---|---|---|
    | `_rb` | `CarController.Update`(181行目) | 入る(`Awake` 先頭で取得。`Rigidbody` 自体が無ければ181行目で例外) |
    | `_input` | `CarController.Update`(135〜178行目) | 入る(`Awake` 先頭で取得。`VehicleInput` 自体が無ければ135行目で例外) |
    | `_axleInfos` | `CarController.Start` / `FixedUpdate` | `runtimeSetting` での上書きはされずシーン保存値のまま(`VehicleTest` は設定済み) |
    | `_driveTrain` | `CarController.Update` / `FixedUpdate` | `VehicleTest` シーンで割り当て済み。`DriveTrainModel` の `_gearsRatio` 等もシーン保存値が残っているが、未設定の新規車では `DriveTrainStep` で例外のおそれ |
    | `_maxSteeringAngle` / `_maxBrakeTorque` / `_maxSideBrakeTorque` | `CarController.FixedUpdate`(211〜213行目) | シーンに保存された古い値(例: `45`, `400`, `250`)のまま動く |
    | `_wheels` | `CarController.Start` → `FixedUpdate` / `PVehicleInfoHUD` | 入る(`Start` は `_axleInfos` がシーン保存済みのため動作) |
    | `_gripController` 側の `_setting` | `GripController.GripStep`(69行目) | `null` のまま(`GripStep` 先頭の `if (... \|\| _setting == null) return;` で安全に抜けるがグリップ更新は止まる) |
  - **return 2: `_input == null` で `return` するとき**(`_driveTrain.SetSetting(runtimeSetting)` の後ろ。既存仕様どおり、S002 の対象外):
    | あとで使われる変数 | 使う場所 | 値が入るか(どう動くか) |
    |---|---|---|
    | `_rb` | `CarController.Update`(181行目) | 入る(`Awake` 先頭で取得、`Rigidbody` があれば) |
    | `_input` | `CarController.Update`(135〜178行目) | `null` のまま(`Update` 135行目で毎フレーム `NullReferenceException`) |
    | `_speedKmh` | `PVehicleInfoHUD.Update`(26行目 `SpeedKmh`) | 更新されない(`Update` 135行目で例外になり181行目へ到達しない。初期値 `0` のまま) |
    | `_maxSteeringAngle` / `_maxBrakeTorque` / `_maxSideBrakeTorque` | `CarController.FixedUpdate`(211〜213行目) | 入る(`runtimeSetting` から設定済み) |
    | `_axleInfos`(`motor`, `steering`) | `CarController.Start` / `FixedUpdate` | 入る(`runtimeSetting` から設定済み) |
    | `_wheels` | `CarController.FixedUpdate` / `PVehicleInfoHUD` | 入る(`Start` は実行される) |
    | `_driveTrain` と `DriveTrainModel` / `EngineModel` 内設定 | `CarController.FixedUpdate` / `PVehicleInfoHUD` | 入る(`return` 前に `_driveTrain.SetSetting(runtimeSetting)` を実行済み) |
    | `_gripController` 側の `_setting` | `GripController.GripStep`(69行目) | `null` のまま(`SetSetting` に到達せず、`GripStep` 先頭ガードで例外は出ないがグリップ更新が止まる) |
    | `_gripController` 側の `_tire` | `GripController.GripStep`(69, 100〜101行目) | 上書きされない(`SetTire` に到達しないためシーン保存値 `Tire_Economy` のまま) |
    | `_tuningController` 及び `_selectedTire` / 表示用フィールド | Inspector 表示(`表示用`) | 入る(`return` 前に `BuildRuntimeSetting` を実行済み) |
  - **return 3: `_gripController == null` で `return` するとき**(`_input == null` チェックの後、`_gripController.SetSetting` の直前):
    | あとで使われる変数 | 使う場所 | 値が入るか(どう動くか) |
    |---|---|---|
    | `_rb` | `CarController.Update`(181行目) | 入る(`Awake` 先頭で取得、`Rigidbody` があれば) |
    | `_input` | `CarController.Update`(135〜178行目) | 入る(直前の `_input == null` チェックを通過済み) |
    | `_speedKmh` | `PVehicleInfoHUD.Update`(26行目 `SpeedKmh`) | 入る(`Update` 181行目で毎フレーム更新) |
    | `_maxSteeringAngle` / `_maxBrakeTorque` / `_maxSideBrakeTorque` | `CarController.FixedUpdate`(211〜213行目) | 入る(`runtimeSetting` から設定済み) |
    | `_axleInfos`(`motor`, `steering`) | `CarController.Start` / `FixedUpdate` | 入る(`runtimeSetting` から設定済み) |
    | `_wheels` | `CarController.FixedUpdate` / `PVehicleInfoHUD` | 入る(`Start` は実行される。`FixedUpdate` 243行目の `_gripController != null` ガードで `GripStep` は呼ばれない) |
    | `_driveTrain` と `DriveTrainModel` / `EngineModel` 内設定 | `CarController.Update` / `FixedUpdate` / `PVehicleInfoHUD` | 入る(`_driveTrain.SetSetting(runtimeSetting)` を実行済み) |
    | `_gripController`(と `_setting` / `_tire`) | `CarController.FixedUpdate`(243〜245行目) | `null` のまま(`FixedUpdate` 243行目の `if (_gripController != null)` ガードでスキップされ例外なし) |
    | `_tuningController` 及び `_selectedTire` / 表示用フィールド | Inspector 表示(`表示用`) | 入る(`BuildRuntimeSetting` を実行済み。タイヤパーツが選ばれていても `_gripController` が無いため `SetTire` は呼ばれない) |
  - **補足(`return` しない／対象外)**:
    - `_tuningController == null` のとき: `return` しないため、上記すべての初期化が行われる(`_tire` の上書きだけ行われず、基準タイヤのまま動く)。
    - `_driveTrain == null` のとき: 既存コードに null チェックが無いため、`Awake` の `_driveTrain.SetSetting(...)`(既存101行目相当)で `NullReferenceException` になる(Inspector 割り当て必須が前提で、S002 の対象外)。
- 変えないこと: `PVehicleInfoHUD` が参照している `SpeedKmh`、`IsWheelGrounded`、`GetForwardSlip`、`GetSidewaysSlip`、`GetGroundHit` などの公開メンバー、FixedUpdate の物理計算。

### DriveTrainModel(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/DriveTrainModel.cs`
- 変えること: `_setting` の型と `SetSetting(...)` の引数の型を `VehicleSettingSO` から `VehicleRuntimeSetting` に変える。
- 変えないこと: `CurrentGear`、`DriveTrainStep`、`ShiftUp`、`ShiftDown` の処理と計算式。

### EngineModel(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/EngineModel.cs`
- 変えること:
  - `_setting` の型と `SetSetting(...)` の引数の型を `VehicleSettingSO` から `VehicleRuntimeSetting` に変える。
  - `private float _torqueMultiplier = 1.0f;`(`/// <summary>` 付き)を追加し、`SetSetting` で `setting.EngineTorqueMultiplier` を受け取る。
  - `EngineStep` の発生トルク計算を `(_torqueCurve.Evaluate(_rpm) * _torqueMultiplier + _internalResistance) * _appliedThrottle;` にする。
- 変えないこと: `EngineRPM`、アイドル制御、レブリミット制御、内部抵抗や慣性モーメントの計算。

### GripController(変更)

- 置き場所: `Assets/_Project/Scripts/Vehicle/GripController.cs`
- 変えること:
  - `_setting` の型と `SetSetting(...)` の引数の型を `VehicleSettingSO` から `VehicleRuntimeSetting` に変える。
  - `public void SetTire(TireDataSO tire)` を追加する(`tire != null` のときだけ `_tire` を差し替える)。`CarController` の `Awake` から呼び出す。
- 変えないこと: `GripStep`、`CalculateGrip`、表示用配列、S001 の警告処理(`Awake` の `_tire == null` エラー確認も残すため、シーン上の `GripController._tire` は空にせず初期タイヤ `Tire_Economy` を入れたまま運用する)。

## 4. 数値(確認用の仮アセット。第6週に調整する)

基準車両 `TestVehicleSO` の主な値: 重さ `700`、最大ブレーキ `100`、最大サイドブレーキ `500`、バネ `35000`、減衰 `4500`、レブリミット `7000`。初期タイヤ `Tire_Economy`(0.8) はシーン上の `GripController` の `_tire` が持っている。

### パーツ枠(`PartSlotSO`) 5つ

| アセット名 | `_slotName` | 置き場所 |
|---|---|---|
| `Slot_Tire` | タイヤ | `Assets/_Project/Datas/PartSlots/` |
| `Slot_AirIntake` | 吸気 | `Assets/_Project/Datas/PartSlots/` |
| `Slot_Suspension` | サスペンション | `Assets/_Project/Datas/PartSlots/` |
| `Slot_Brake` | ブレーキ | `Assets/_Project/Datas/PartSlots/` |
| `Slot_WeightReduction` | 軽量化 | `Assets/_Project/Datas/PartSlots/` |

### テスト用パーツ(`TuningPartSO`) 6つ

`_partName` は空のままにする(`PartName` がアセット名を返すため、表示名もアセット名と同じになる)。

| アセット名 | 枠 | 変更内容(Modifiers / TireData) | 置き場所 | 装着後の狙い値(仮) |
|---|---|---|---|---|
| `Part_Tire_HighGrip` | `Slot_Tire` | `_tireData = Tire_HighGrip` | `Assets/_Project/Datas/TuningParts/` | グリップ `1.2`(乾いた路面) |
| `Part_AirIntake_Sports` | `Slot_AirIntake` | `EngineTorqueMultiplier` × `1.3`、`RevLimitRPM` + `500` | `Assets/_Project/Datas/TuningParts/` | 出力倍率 `1.3`、レブ `7500` |
| `Part_Suspension_Sports` | `Slot_Suspension` | `Spring` × `1.5`、`Damper` × `1.5` | `Assets/_Project/Datas/TuningParts/` | バネ `52500`、減衰 `6750` |
| `Part_Brake_Sports` | `Slot_Brake` | `MaxBrakeTorque` × `3.0` | `Assets/_Project/Datas/TuningParts/` | 最大ブレーキ `300` |
| `Part_WeightReduction_Stage1` | `Slot_WeightReduction` | `Mass` + `-100` | `Assets/_Project/Datas/TuningParts/` | 重さ `600` kg |
| `Part_WeightReduction_Stage2` | `Slot_WeightReduction` | `Mass` + `-200` | `Assets/_Project/Datas/TuningParts/` | 重さ `500` kg(排他確認用) |

## 5. 触ってよいファイル

- 新しく作る:
  - `Assets/_Project/Datas/PartSlotSO.cs`
  - `Assets/_Project/Datas/TuningPartSO.cs`
  - `Assets/_Project/Scripts/Vehicle/VehicleRuntimeSetting.cs`
  - `Assets/_Project/Scripts/Vehicle/VehicleTuningController.cs`
- 変える:
  - `Assets/_Project/Scripts/Vehicle/CarController.cs`
  - `Assets/_Project/Scripts/Vehicle/DriveTrainModel.cs`
  - `Assets/_Project/Scripts/Vehicle/EngineModel.cs`
  - `Assets/_Project/Scripts/Vehicle/GripController.cs`
- 上記以外は変えない。

## 6. Unity での設定内容(点検合格後に指示役が CLI で実施)

1. 4. の置き場所(`Assets/_Project/Datas/PartSlots/` と `Assets/_Project/Datas/TuningParts/`)に、`PartSlotSO` アセット5つと `TuningPartSO` アセット6つを作成する。
2. `VehicleTest` シーンの `TestVehicle_NewCarCon` に `VehicleTuningController` を追加し、`CarController` の `_tuningController` に割り当てる。
3. 初期状態(`_equippedParts` 空)でシーンを保存する。

## 7. 受け入れ条件

Play 確認はユーザーが実施する。数値の確認は Hierarchy で `TestVehicle_NewCarCon` を選び、Inspector の `VehicleTuningController > 表示用` を見る。
走りの比較(加速・ブレーキ・旋回)は未装着と全装着で同じ操作にそろえて比べ、確認が終わったら `_equippedParts` を空に戻し、テスト中に変更したシーンは保存しない(6. で作った初期状態・空のままを保つため)。

- [ ] コンパイルエラーと警告がない
- [ ] `CarController`・`DriveTrainModel`・`EngineModel`・`GripController` にパーツごとの `if` 分岐が書かれていない
- [ ] 未装着時の表示値: `_equippedParts` を空にして Play すると、`VehicleTuningController > 表示用` の値が基準(`_currentMass=700`、`_currentMaxBrakeTorque=100`、`_currentMaxSideBrakeTorque=500`、`_currentSpring=35000`、`_currentDamper=4500`、`_currentEngineTorqueMultiplier=1`、`_currentRevLimitRPM=7000`、`_currentTireName` = 「基本設定のまま」)になる
- [ ] 未装着時のタイヤ: `_equippedParts` を空にして Play すると、`TestVehicle_NewCarCon` の Inspector 内 `GripController` の `_tire` が `Tire_Economy` のままである
- [ ] 未装着時の走行: `_equippedParts` を空にして Play したとき、これまでどおり加速・ブレーキ・旋回ができる
- [ ] 全装着時の表示値: 5枠(`Part_Tire_HighGrip`、`Part_AirIntake_Sports`、`Part_Suspension_Sports`、`Part_Brake_Sports`、`Part_WeightReduction_Stage1`)をすべて装着して Play すると、`VehicleTuningController > 表示用` の値が4. の表どおり(`_currentMass=600`、`_currentMaxBrakeTorque=300`、`_currentMaxSideBrakeTorque=500`、`_currentSpring=52500`、`_currentDamper=6750`、`_currentEngineTorqueMultiplier=1.3`、`_currentRevLimitRPM=7500`、`_currentTireName=Tire_HighGrip`)になる
- [ ] 全装着時のグリップ反映: 同じ5枠全装着で Play し、車体が `Ground_Flat`(タグ `Ground_Tarmac_Dry`)に着地したあと、Inspector の `GripController > 表示用` にある `_forwardGrip` と `_sidewaysGrip` の各要素(`0〜3`)が `1.2` になる(※ 車体が空中から落ちる着地前に `0` が見えても問題ない)
- [ ] `EngineModel` への反映: 同じ5枠全装着で Play 中に Hierarchy で `EngineTest` を選び、Inspector の `EngineModel` の `_revLimitRPM` が `7500` になっている
- [ ] `Rigidbody` への反映: 同じ5枠全装着で Play 中に Hierarchy で `TestVehicle_NewCarCon` を選び、Inspector の `Rigidbody` の `Mass` が `600` になっている
- [ ] 加速の差: 止まった所からアクセルを全開にして同じ秒数での HUD 速度表示を比べ、未装着時より全装着時の方が加速が鋭い
- [ ] ブレーキの差: 同じ速度まで加速してからブレーキを踏み、未装着時より全装着時の方が短い距離で止まれる
- [ ] 旋回の差(ロール): 同じ速度・同じハンドル操作でカーブを曲がったとき、未装着時より全装着時の方が車体の傾き(ロール)が抑えられる
- [ ] 旋回の差(グリップ): 同じ速度・同じハンドル操作でカーブを曲がったとき、未装着時より全装着時の方が曲がりやすい(グリップが高い)
- [ ] 排他確認(値): `_equippedParts` に 1番目 `Part_WeightReduction_Stage1`、2番目 `Part_WeightReduction_Stage2` の順で並べて Play すると、`_currentMass` が `400` ではなく後ろの Stage2 分だけの `500` になる
- [ ] 排他確認(警告): 上の排他確認で Play したとき、Console に同じパーツ枠の重複警告が 1 回出る
- [ ] 元アセット不変: Play 終了後、元の `Assets/_Project/Datas/VehicleDatas/TestVehicleSO.asset` を Inspector で開いて、数値(`_mass=700` 等)が書き換わっていない

## 8. 対象外

- ショップ購入・所持金・カスタム画面の UI(M4・M6)
- 過給器(ターボ・スーパーチャージャー)のブースト圧とラグの物理(別題材 S003 以降)
- 車高調やギア比のプレイヤー自由調整(セッティングシート)の UI と保存(将来 `VehicleTuningController` の合成の最後に上乗せできる構造にするのみ)
- 不可逆チューンの購入制限(ショップ UI 側で制御する)
- `TestVehicleSO` のトルクカーブ `7000rpm` 超の点の追加、および AT シフトアップ回転数の変更(既存の未解決事項・第6週以降の調整)
- `VehicleStatType` 17項目のうち、上記7. で直接試す6項目(とタイヤ)以外の残り11項目の実走テスト(つなぎ間違い防止の構造は実装するが、実走検証は後の題材・調整で行う)
- パーツの数値バランス調整(第6週)

## 9. 未決定

- なし(S002 の数値はすべて仮で、第6週に調整する。確認しない残り11項目は対象外に明記)。
