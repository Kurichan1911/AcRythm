# AcRhythm 引き継ぎドキュメント

作成日: 2026-11-24 / 最終更新: 2026-12-15 / 対象: **Unity 6000.7.0f1（Unity 6.7 LTS）** の 3D アクション × リズムゲーム（プロトタイプ段階）
このドキュメントは、別の AI がこのプロジェクトの作業を引き継ぐためのものです。**先に「2. ユーザーとの作業ルール」を必ず読んでください。**

---

## 1. プロジェクト概要

- ゲーム像: **DarkSouls のようなアクションゲームにリズム要素を足したもの**。
  - 3D アクション。リズムに合わせて攻撃・防御・パリィを行う。
  - 敵の攻撃もリズムに合わせて行われる（「構え＝予備動作」→「攻撃の着弾」）。
  - 楽曲の BPM を自動で読み取り、曲の BPM に合わせてプレイのテンポも変わる（C フェーズで実装）。
- 拍の表現: 敵や HUD のエフェクトが曲にノる。プレイヤーキャラクターも曲にノる。
- 曲: ゲーム側が用意する内蔵曲に加え、**プレイヤーが用意した音楽ファイルもゲーム内で使えるようにする**。対応形式は **wav と ogg**、ストリーミング読み込みも実装予定。
  - オーディオは **Unity 内蔵のオーディオシステム**を使う。CRI ADX（ADX LE の環境はあるが）は**不採用**。
  - **カスタム曲のインポートと BPM 解析**: **ゲーム本編開始前のメニュー画面**で行う。BPM 解析ロジック（`bpmAnalyzer`）は内蔵曲用オフライン解析とカスタム曲のインポート時解析で**共通化**する（システムは自作）。
  - **楽曲の遷移**: 本編中の曲の切り替え・遷移は**ゲーム側で管理**する（解析済みの BPM・`firstBeatOffset` を `beatClock` に渡して再生）。
- 最初のプロトタイプ範囲: メトロノームのみの音声（`Metronome_120bpm.wav`）、敵 1 種（ダミー）、攻撃・防御・パリィ、パリィ後の致命攻撃。

## 2. ユーザーとの作業ルール（最重要）

1. **新規スクリプトは「全文」をチャット上で見せる。既存スクリプトについては、全体の 6 割以上に変更が加えられる場合を除いて変更点のみを提示する**。ヒントだけ、ファイル渡しは不可。ユーザーが自分で打ち込む。
2. ユーザーは**Unity の編集操作を 1 から優しく**教えてほしい（右クリックのメニュー名、どの欄に何をドラッグするか、まで書く）。
3. **ユーザーの命名規則に合わせる**: クラス名・メンバーともに lowerCamelCase（例: `beatClock`, `playerCombat`, `enemyBase`, `secPerBeat`, `currentBeat`）。メソッド名は PascalCase。
4. **ユーザーが発言した際には、毎回 Unity プロジェクト（`AcRythm` フォルダ／ブランチ `kuri's_Workspace` 限定）のデータをチェックする**。Unity のプロジェクトデータ（`Assets/`・`ProjectSettings/`・`Packages/` 等）は**読み取り専用**とし、特別な許可がない限り変更を加えない（編集してよいのは `AcRythm/AntigravityWorkSpace/handoff_AcRhythm.md` のみ）。最新のプロジェクトファイルを必ず読み直してから診断する（過去に古いバージョンから誤診した前例がある）。ミスはユーザーのコードでも自分の説明でも率直に指摘・訂正する。
5. 判断の時刻は**すべて `AudioSettings.dspTime`** で統一する。人間向けの窓は ms、リズム定義は拍／ティックで持つ。
6. 調整値（パリィ窓など）は「後でまとめて調整する」とユーザーが述べている。今は勝手に決め込まず、案として提示する。
7. 返答は日本語。
8. 条件の変更や進捗状況の変更に応じて、この `AcRythm/AntigravityWorkSpace/handoff_AcRhythm.md` を随時編集・更新する（**本ドキュメントの編集・更新にユーザー許可を取る必要はない**。引き継ぎ資料として必要な情報が過不足なく入るように保つこと）。**特にタスクが完了した際は、実装した具体的な内容と完了した旨（完了日含む）を必ず本ドキュメント（セクション 8）に記述する。**

## 3. 技術前提

- **Unity 6000.7.0f1（Unity 6.7 LTS）**（2026-12-11 に 6000.5.2f1 からアップデート確認済み。`com.unity.inputsystem` 6.7.0 / `com.unity.ugui` 2.7.0 / `com.unity.render-pipelines.universal` 17.7.0 / `com.unity.visualeffectgraph` 17.7.0）。**URP（Universal Render Pipeline）** で動作（2026-12-15 移行完了、`Assets/Settings/AcRhythm_URP.asset`）。**新 Input System をデバイスから直接読む**（`Keyboard.current`, `Mouse.current`, `Gamepad.current`）。`using UnityEngine.InputSystem;`
  - 注意: Unity 6.5 以降では `Object.GetInstanceID()` が廃止（CS0619 エラー）のため使用しないこと（参照キーが必要な場合はオブジェクト参照そのもの等を使う）。戦闘中のプロトタイプ HUD（`beatHud` / `statusHud`）は IMGUI で描画し、メニュー画面（`protoTitle.unity` / `pauseMenu`）からは公式パッケージ **`Unity UI (com.unity.ugui)`**（`Canvas` / `Panel` / `Button` / `EventSystem`）を導入・活用する。
- `CharacterController`、`ScriptableObject`、`[DefaultExecutionOrder]` を使用。
- Inspector は interface フィールドをシリアライズできないため、共通窓口は **abstract な基底クラス**（`enemyBase`）にしている。
- 拍の時計: `beatClock`（dspTime ベース）。`PlayScheduled` で startDelay 0.5 秒後に再生開始。
  - `/home/claude/proto/BeatClock.cs`・`BeatPulse.cs` は**最初にアシスタントが書いた PascalCase 版**（`SecPerBeat`, `CurrentBeat`, `BeatToDspTime`, `OnBeat`）。ユーザーの実際のスクリプトは lowerCamelCase（`beatClock`, `secPerBeat`, `currentBeat`）に直してある。**正本はユーザーの手元の Unity プロジェクト**で、このサーバ上の proto は古い。

### 3.1 3D モデル・ワールドのスケール基準（モデル制作依頼時の目安）
- **基本単位**: **`1 Unity Unit = 1m`**（実寸スケール、インポート時 `Scale = (1, 1, 1)`）。
- **原点（Pivot）・向き**: キャラクター・敵は**両足裏の地面中央（`Y = 0`）を原点**、`+Z` が正面、`+Y` が上。武器は**グリップ（握る位置）を原点**。
- **キャラクターサイズ目安**:
  - プレイヤー: 身長 `1.7m 〜 1.8m`
  - 通常エネミー（人型）: `1.8m 〜 2.2m`（3 人称の背中越しカメラでも敵の予備動作が見やすいよう一回り大きめ推奨）
  - 中型敵: `2.5m 〜 3.5m` ／ 大型ボス: `4.0m 〜 6.0m`
- **武器全長目安**: 短剣 `0.4〜0.5m`、直剣・盾剣 `0.9〜1.1m`（盾 `0.6〜0.8m`）、太刀 `1.2〜1.4m`、大剣・大槌 `1.6〜2.0m`。
- **ワールドサイズ目安**: 雑魚戦エリア `15〜25m` 四方、通路幅 `4〜6m` 以上（天井高 `4〜5m` 以上）、ボス戦アリーナ直径 `30〜45m`。

### 3.2 Unity 6.7 LTS（6000.7）調査結果・開発サポート用リファレンス（2026-12-11 調査）

Unity 6.7 LTS（`6000.7`）は **Unity 6 世代の最終メジャーリリース（2028 年末まで保守される長期サポート版）** であり、次期 `Unity 7`（CoreCLR 移行）への橋渡しバージョンである。今後のコード提示・設計では常に以下を参照すること。

#### (1) 本作への好影響・活用できる事項
- **長期サポートの安定基盤**: 2 年間の LTS 保守が保証されるため、本作を完成・リリースまで同一メジャーバージョンで安全に開発できる。
- **現行オーディオ／入力／UI 設計の適合確認**:
  - `AudioSource.PlayScheduled(double dspTime)`（`beatClock` の中核）、`Input System 6.7.0`、`uGUI 2.7.0`、`UnityWebRequestMultimedia.GetAudioClip` はすべて Unity 6.7 LTS の現行推奨ルートに合致。
  - **カスタム曲ストリーミングと BPM 解析の注意点（C3/C4 直結）**: `DownloadHandlerAudioClip` で `streamAudio = true` にしたストリーミング `AudioClip` は `AudioClip.GetData` で全サンプル配列を一括取得できないため、**「タイトルメニューでのインポート時は波形を読み取って `bpmAnalyzer` で解析し JSON キャッシュ保存 → ゲーム本編再生時は `streamAudio = true` で省メモリストリーミング再生」**という本作の分離設計が最適解となる。
- **`MethodReload`（プレイ中のメソッド単位ホットリロード）＆ Steam 向け Build Profile 最適化**: 今後の当たり判定調整や B フェーズの判定窓チューニングの反復効率が向上。
- **URP のリアルタイム間接光 `Surface Cache GI (SCGI)`・統合 Upscaler（DLSS/FSR/MetalFX）・Shader Graph Stencil 拡張**: ライトマップベイク不要で動的な間接バウンス光が得られる `SCGI` は、本作のビジュアル方針『黄昏のからくり廃墟』『輪郭線なしスタイライズド 3D PBR ＋ 黒曜石・星雲の発光コア』と非常に相性が良い（2026-12-15 に URP 移行済みのためいつでも活用可能）。

#### (2) 本作への悪影響リスク・開発時の注意事項
- **【解決済・2026-12-15 URP 17.7.0 移行完了】`Built-in Render Pipeline (BiRP)` の非推奨対応**:
  - Built-in RP は Unity 6.5 から非推奨となったため、2026-12-15 に `com.unity.render-pipelines.universal` 17.7.0（`Assets/Settings/AcRhythm_URP.asset`）へ移行完了済み。今後作成するマテリアル・仮武器・シェーダーはすべて URP（`Universal Render Pipeline/Lit` 等）で統一すること。
- **旧 Obsolete API の「警告 → コンパイルエラー（CS0619）」昇格**:
  - Unity 6.6 まで警告だった旧 API の多くが 6.7 でコンパイルエラーに昇格している。
  - **`Object.GetInstanceID()` は完全エラー（CS0619）**: Unity 6.5+ / 6.7 LTS では 64-bit 構造体の **`Object.GetEntityId()`（`EntityId` 型）** に置き換わった。`EntityId` を `int` にキャストしたり `.GetHashCode()` で代用すると衝突バグを起こすため厳禁（Dictionary キーにはオブジェクト参照そのものか `EntityId` を使うこと）。
  - **外部アセット／古いサンプルコードの注意**: C3 のファイル選択等で古い Asset Store 製プラグインや旧記事のコードを流用すると `GetInstanceID()` や旧 API でビルドエラーになりやすいため、標準 API・6.7 準拠コードで実装する。
- **CoreCLR（Unity 7）を見据えたクリーンな名前空間管理**:
  - `Project Auditor` で Mono 固有依存をチェック可能。Visual Studio 自動補完で混入しやすい `using UnityEditor.*`（ビルド不可）や不要なシステム名前空間（`System.Data.SqlTypes` 等）は都度除去する。

#### (3) サポート終了・非推奨（Deprecated / Removed）一覧（使用禁止 API チェックリスト）
- **レンダリング／ライティング**:
  - `Built-in Render Pipeline`：非推奨（6.7 LTS 中は保守継続、将来廃止 → **URP 推奨**）。
  - `Enlighten Realtime GI` および関連 `DynamicGI` API：**6.7 LTS が最終サポート（非推奨警告）**、Unity 7.0 で完全削除予定（代替：URP `Surface Cache GI`）。
  - `Progressive CPU Lightmapper`：非推奨・将来削除予定（代替：`Progressive GPU Lightmapper` / `Compute Light Baker`）。
  - `OcclusionArea` / `OcclusionPortal` 等の旧 Baked Occlusion Culling API：非推奨（代替：`GPU Occlusion Culling`）。
- **オブジェクト識別**:
  - `Object.GetInstanceID()` / `Resources.InstanceIDToObject(int)` / `EditorUtility.InstanceIDToObject(int)`：**エラー（CS0619）** → `GetEntityId()` / `EntityIdToObject(EntityId)` を使用。
- **オーディオ（リズムゲーム実装時に特に注意）**:
  - `AudioSettings.speakerMode` 直接変更・`SetDSPBufferSize`：非推奨 → `AudioSettings.GetConfiguration()` ＋ `AudioSettings.Reset(config)` を使用。
  - `AudioSource.Play(ulong delay)` のサンプル遅延引数：非推奨 → **`AudioSource.PlayScheduled(double dspTime)`** または `PlayDelayed(float)` を使用。
  - 配列を新規返却する旧 `AudioSource.GetOutputData(int, int)` / `GetSpectrumData`：Obsolete → 事前確保した `float[]` 配列を渡すオーバーロードを使用。
  - `AudioClip.Create` の旧 `_3D` 引数付きオーバーロード：非推奨 → `AudioSource.spatialBlend` で 2D/3D を制御（`combatSfx.cs` で対応済み）。
  - `WWW` / `UnityWebRequest.GetAudioClip`：削除・Obsolete → **`UnityWebRequestMultimedia.GetAudioClip`** を使用。
- **UI（`com.unity.ugui` 2.7.0 / TextMeshPro）**:
  - `TMP_Text` の旧 RTL 設定（`m_isRightToLeft`）→ `TMP_Text.textDirection` に移行。`TMP_Glyph` / `FaceInfo_Legacy` / `KerningPair` 等の旧構造体は非推奨。
- **Playables / その他**:
  - `PlayableBehaviour.PrepareData`：非推奨警告・将来削除予定。

## 4. これまでに決まった設計（確定事項）

### 4.1 進行順序
**A → B → C → D**（ユーザー承認済み）
- A = プロトタイプ完成（敵の攻撃パターン → 敵の共通窓口 → プレイヤー HP/被弾 → 拍の見た目と手応え）
- B = 手触りの調整
- C = 曲・BPM 機能
- D = ゲームの広がり（ロックオン、アニメーション、敵の種類、ボス、メニュー）

### 4.2 敵の攻撃
- 攻撃パターンは Inspector で設定する ScriptableObject（メニュー `Rhythm/Attack Pattern`）。
- **構え（windup）と攻撃（attack）は別リスト**で管理（例: 3 連符の 1・2 個目で構え、3 個目で攻撃、という指示ができる）。
- 拍の位置は `beatTime` 構造体: `beat + subdivision + subIndex`、**1 拍 = 480 ティック**（3 連符が割り切れる）。
- 将来 3 連符など複雑なリズムにも対応できる設計。
- 敵の攻撃は着弾時刻 (`impactDsp`) と `damage`（既定 10）を持つ。

### 4.3 パリィ
- 判定は**入力時刻**基準。着弾 `impact` が `[parryStartDsp − parryLate, parryStartDsp + parryWindow]` に入れば成功。
- 敵は着弾の `parryLateTolerance`（= `parryLate`）秒**後**に `ReceiveAttack` を呼ぶ（遅れ入力を待つ「判定の遅延呼び出し」）。
- 成功したらパリィ入力を消費（`parryStartDsp = -∞`）。同拍に複数敵が攻撃しても 1 回のパリィで弾けるのは 1 体のみ（ロックオン実装時に再検討）。
- 失敗（空振り）すると硬直（`parryRecovery`）。
- 成功すると敵は**崩れ（stagger）**状態になり、パターンは中断され、**次のグリッド拍（4 拍刻み、`gridBeats = 4`）から再開**。
- 崩れは時間ベース（`staggerEndDsp`、`isStaggered` は dspTime から算出）。`staggerBeats` は敵ごとに設定可能（2 超の値も使う）。構えが実行されるべき拍に崩れているときは、その拍の構えと攻撃を実行しない。
- **致命攻撃（riposte）**: 崩れ中の敵に 1 回だけ当たる。当てたら崩れは終わる。パリィは「大ダメージを狙うリスクとリターン」の位置づけ。致命攻撃の入力は自由入力（拍に縛らない）。
- パリィは**武器が変わっても同じ判定**（後で変更する可能性あり）。大剣・太刀はパリィ不可。

### 4.4 攻撃（プレイヤー）
- 入力は**自由入力**（拍に縛らない）。ただし**最寄りの拍とのズレ（ms）が小さいほどダメージが大きい**。
- ダメージ = `attackDamage × damageCurve.Evaluate(Clamp01(|ズレms| / falloffMs))`（武器導入後はさらに `weaponData.damageMultiplier` を掛ける）。既定カーブは `AnimationCurve.Linear(0, 2, 1, 0.5)`、`falloffMs = 200`。
- JUST ≤ 40ms / GOOD ≤ 90ms はデバッグ表示用（`Debug.Log`）。
- **当たり判定の方針**: プロトタイプ段階では距離判定（`ApplyAttackHit`）で仮実装し、**将来的（D フェーズ）には武器モデルの当たり判定（コライダー）でヒットを決める**。

### 4.5 被弾
- 被弾 100%、ガード 30%（`guardDamageMultiplier`）、パリィ成功 0%、**カウンター成功はガードよりさらに軽減**（案: 15%）。
- プレイヤー最大 HP 200。HP 0 で `Down` 状態（何もできない）。

### 4.6 ロックオン（確定・実装完了）
- キーボード `T` ／ マウスミドルクリック ／ ゲームパッド右スティック押し込み（`R3`）でロックオンの ON/OFF トグル（敵が範囲外・視野外のときはプレイヤー背後へのカメラリセット）。
- ロックオン中はカメラが対象を追従し、プレイヤーは対象へ正対したまま平行移動（ストレイフ）、攻撃・致命攻撃もロック対象を優先、敵胸元にロックマーカーを表示。
- ロックオン中に**右スティックを左右に倒す**（キーボード `← / →` またはマウスホイールでも可）と、その方向にいる別の敵へ対象を切り替える。

### 4.7 入力割り当て（確定）

| 操作 | キーボード・マウス | ゲームパッド |
|---|---|---|
| 主攻撃 | 左クリック（／Enter） | R1 |
| サブ入力（武器ごと。大剣のチャージ等） | 右クリック | L1 |
| ガード（押している間） | C | R2 |
| パリィ | F | L2 |
| ターゲットロック（ON/OFF） | T ／ ミドルクリック | 右スティック押し込み（R3） |
| ロック対象の左右切り替え | ← ／ →（またはホイール） | 右スティック左右 |
| ポーズ／システムメニュー開閉 | Esc | Start（閉じる: 東ボタン B/○ も可） |

## 5. 武器システム設計

武器種ごとに攻撃の入力方法が変わる。**確定 5 種（直剣・短剣・盾剣・太刀・大剣）は実装完了済み**、残る案 3 種（曲剣・槌・大槌）と候補 1 種（双剣）は未着手。設計の詳細・譜面のピアノロール・BPM 換算は添付の **`weapon_rhythm_design.xlsx`**（7 シート）にまとめてある。

### 5.1 表記
- ●押す ／ ━押し続け ／ ○離す ／ ◆攻撃判定 ／ ▼敵の着弾。1 拍あたりのマス数 = 拍の細かさ（8 分=2、3 連符=3、16 分=4 など）。
- 系統: タップ系 / ホールド系 / 二ボタン系 / 待ち（カウンター）系。

### 5.2 武器一覧（状態: 確定 = ユーザーが決定、案 = アシスタント提案で未確認、候補 = 未採用）

| 武器 | 状態 | 入力 | 判定の基準 | 備考 |
|---|---|---|---|---|
| 短剣 | 確定 | タップ。押した瞬間に攻撃判定 | 押す瞬間（8 分まで連打） | 攻撃距離が短い（1.6m）＋8 分の手数＋致命攻撃倍率高め（1.3）。タイミングの厳しさは全武器共通で `timingWindowMul` から調整可能 |
| 直剣 | 確定 | 1 拍長押し → 離す | 押す＋離す | 扱いやすい標準。攻撃距離はある程度。攻撃力の基準 1.0。攻撃判定は離した瞬間 |
| 大剣 | 確定 | 右（サブ）でチャージしながら、左クリックをリズムに合わせて押す → 右を離して解放 | 押す（最大 3 回蓄積）＋離す（解放ボーナス） | 大ダメージ。**パリィ不可**。チャージ中は**被ダメージ 0.8 倍＋ひるみにくい**（強靭 `subChargePoise` を超えると中断）。右を離す瞬間も拍の頭に合わせるとさらに威力上昇 |
| 盾剣 | 確定 | 半拍ホールド（拍の頭で押し、裏拍で離す） | 押す＋離す | 攻撃力は通常程度。**カウンター: 押す瞬間を敵の着弾に合わせる**（敵の攻撃後すぐ反撃）。パリィ可 |
| 太刀 | 確定 | 1 拍ホールド（拍の頭で押し、次の拍の頭で離す） | 押す＋離す | **パリィ不可**。通常攻撃力は直剣より少し低い。**カウンター: 長押し中に着弾タイミングで離す（居合）**、倍率が高い |
| 曲剣 | 案 | 3 連符で 3 回タップ | 押す瞬間 | 全て合うと最後が強攻撃。外すとコンボ切れ |
| 槌 | 案 | 2 拍長押し → 離す | 押す＋離す | 崩し・ガード破り。離しが拍の頭に合うと崩れる案 |
| 大槌 | 案 | 4 拍（1 小節）長押し → 離す | 押す＋離す | 一発に賭ける。溜め中の移動・パリィ不可、スーパーアーマーかは未決 |
| 双剣 | 候補（未採用） | 左右を 8 分で交互押し | 押す瞬間 | 採否は未決 |

※ 槍は案から削除済み。

### 5.3 判定ルール（確定）
- ホールド系は**押す瞬間と離す瞬間の両方**を判定（重み付き平均で合成。初期案 0.5 / 0.5。武器ごとに変えるかは未決）。
- **最短入力間隔ルール**: 武器のリズムの刻みが最短入力間隔より短くなる（高 BPM）場合、**2 倍の長さ（8 分音符 → 4 分音符など）にして判定**する。最短入力間隔の初期案は 150ms。換算結果: 120BPM では 8 分音符 = 250ms だが、**8 分音符の刻みは BPM220 以上で 2 倍化が起きる**（xlsx「BPM換算」シートが式で連動）。
- **カウンター**:
  - 窓はパリィより少し厳しい。盾剣は太刀より広く（ほぼパリィと同じ合計）、太刀はさらに少し厳しい。
  - 対象は将来は「武器を振ったときの当たり判定」で決める。実質は**攻撃してきた敵本人**に返す。
  - 成功時の被ダメージはガードより軽減。
  - 初期案（調整前提）: 盾剣 前 40ms／後 50ms、倍率 ×2。太刀 前 30ms／後 40ms、倍率 ×4。

### 5.4 パラメータ初期値（xlsx「パラメータ」シートより）

| 項目 | 値 | 状態 |
|---|---|---|
| パリィ 早押し猶予（着弾の前） | 60ms | 現在値 |
| パリィ 遅押し猶予（着弾の後） | 40ms | 現在値 |
| パリィ空振り後の硬直 | 400ms | 現在値 |
| 被弾／ガード／パリィ成功／カウンター成功 | 100%／30%／0%／15% | 現在値／現在値／現在値／**案** |
| 最短入力間隔 | 150ms | 案 |
| 攻撃動作の長さ（硬直） | 1 拍 | 現在値（武器ごとは未定） |
| ホールドの押し／離し重み | 0.5／0.5 | 案 |
| 通常攻撃力 | 直剣 1.0／盾剣 1.0／太刀 0.8 | 現在値／案／案 |

**注意**: パリィ窓の式は修正済み（旧: `parryEndDsp + parryWindow` で窓が二重になっていた → 現: `parryStartDsp + parryWindow`）。**修正により実効の「早押し側」の窓が半分になった**ため、Inspector の値（parryWindow / parryLate）は B フェーズで再調整が必要。ユーザーが直近で使っていた手触りの値は parryWindow = 0.06、parryLate = 0.04（ただし式修正前の挙動に対する値）。調整はユーザーが「あとでやる」と述べている。

## 6. 実装の現状（ユーザーの Unity 側のスクリプト）

> 以下は 2026-12-15 時点に `kuri's_Workspace` ブランチの Unity プロジェクト（`Assets/Scripts/`）で実在・動作を確認した状態。毎回必ず最新ファイルを読み直して確認すること。

| ファイル | 内容 |
|---|---|
| `beatClock.cs` | dspTime ベースの拍時計。`secPerBeat`, `currentBeat`, `songTime`, `isPlaying`, `Bpm`, `FirstBeatOffset`, `volume`, `BeatToDspTime(beat)`, `OnBeat` / `OnSongChanged` イベント、`Play()`, `PlaySong(clip, bpm, offset, loop, newVolume)`, `Stop()`, `[ContextMenu] AnalyzeCurrentClip()` |
| `beatPulse.cs` / `beatBob.cs` | 拍に合わせて膨らむ／上下に揺れる見た目（確認用） |
| `playerMove.cs` | 移動。`speedMul` プロパティ、`moveBlocked`（ポーズ中停止）、`lockOn` 連携（ロックオン中は敵へ正対してストレイフ移動） |
| `followCamera.cs` | マウス＋右スティックで視点操作。`lockOn` 連携（ロックオン中の自動追従・俯角補正 `lockPitchOffset`、空振り時のプレイヤー背後へのカメラリセット） |
| `beatTime.cs` | `ticksPerBeat = 480`、`ToTicks()`、`ToBeats()`、`IsValid` |
| `attackPattern.cs` | `windupCue { beatTime time }`、`attackCue { beatTime impact; float damage = 10 }`、`attackPattern { beatTime length; List<windupCue> windups; List<attackCue> attacks; OnValidate で警告 }` |
| `enemyAttacker.cs` | `[DefaultExecutionOrder(10)]`。パターンを dspTime で実行。`OnEnemyWindup` イベント、パリィ時 `InterruptPattern`、`NextGrid`、着弾＋`parryLateTolerance` 後に `player.ReceiveAttack` を呼ぶ、`clock.OnSongChanged` による `HandleSongChanged` 拍グリッド再同期 |
| `enemyBase.cs` | abstract。static `all` リスト、HP、`staggerBeats`、`isStaggered`/`isDown`/`staggerEndDsp`、`topWorldY` / `centerWorldPos`、`StartStagger`、`TakeDamage`、`TakeRiposte`、`CheckDown` |
| `dummyCombat.cs` | `class dummyCombat : enemyBase`。Renderer の色で状態表示 |
| `playerCombat.cs` | 確定 5 武器（`Tap` / `Hold` / `SubCharge`、押しカウンター・離し居合カウンター、パリィ・ガード・致命攻撃）を dspTime 基準で統合処理。`OnJudge` イベント通知、`lockOn` 優先ターゲット選択、`ApplyAttackHit` 分離済み |
| `playerInput.cs` | **W1 完了**。`inputButton`（`Tick` / `SyncHeld`）+ `[DefaultExecutionOrder(-10)]` の `playerInput`（`attack`, `sub`, `guard`, `parry`, `lockOn`、ポーズメニュー開閉時の `SetInputBlocked` 対応） |
| `weaponData.cs` | **W2 完了**。`weaponInputType` / `counterTrigger` / `weaponData : ScriptableObject`（`GetEffectiveBeats`、`timingWindowMul`、カウンター窓、SubCharge 設定）。`Assets/Weapons/` に 5 種（直剣・短剣・盾剣・刀・大剣）作成済み |
| `weaponRangeView.cs` | **W2.5 完了**。プレイ中に現在武器の `currentAttackRange` を足元リング（`LineRenderer`）で可視化（射程内に敵がいると緑色に変化） |
| `beatHud.cs` | **A4 完了**。画面下部中央に左右から中央へ収束する拍バー＋4 拍アクセント＋武器刻みサブバー（`GetEffectiveBeats` 連動）＋判定ポップ（`JUST` / `PARRY!!` / `COUNTER!!` 等）を描画 |
| `statusHud.cs` | **A4・D1 完了**。画面左上のプレイヤー HP バー（黄色遅延ダメージゲージ付き）・武器／サブチャージ段階表示、敵頭上追従 HP バー＋崩れ残り時間ゲージ、ロックオン対象への十字レティクルマーカーを描画 |
| `combatSfx.cs` | **A4 完了**。2D（UI 系）と 3D（空間定位ステレオプール）両対応の効果音システム。`Clip` 未設定時は手続き生成の仮音を自動合成 |
| `bpmAnalyzer.cs` | **C4-1 完了**。内蔵曲オフライン解析とカスタム曲インポート時解析で共用する純 C# の BPM・拍頭オフセット（`firstBeatOffset`）解析クラス（2 帯域オンセット＋自己相関＋位相折り畳み、`Analyze` / `AnalyzeAsync`） |
| `songData.cs` | **C1・C5 完了**。`ScriptableObject`（`Rhythm/Song Data`）。曲タイトル・`AudioClip`・`bpm`・`firstBeatOffset`・`volume`・`loop`、`[ContextMenu]` で `AnalyzeClip` / `DoubleBpm` / `HalfBpm` を提供。`Assets/songs/` に 3 曲作成済み |
| `songManager.cs` | **C1・C3 完了**。楽曲リスト管理、フェードアウト付き遷移（`TransitionTo` / `TransitionToNext`、`M` キーテスト切替）、起動時のカスタム曲ストリーミング読み込み＆内蔵曲フォールバック（`PlaySelectedCustomSong` / `TransitionToCustom`）、`OnDestroy` での動的 `AudioClip` 解放 |
| `customSongSession.cs` | **C3・C4-2 完了**。`customSongEntry` と `static class customSongsSession`（**注意: ファイル名は単数、クラス名は `s` あり**）。シーン間の選択曲保持、`Application.persistentDataPath/CustomSongs` 管理（`customSongFolder`・`OpenCustomSongFolder`）・`.wav`/`.ogg` スキャン＆コピー、`UnityWebRequestMultimedia.GetAudioClip`（`streamAudio` 切替対応）による読み込み、`SaveToCache` による JSON キャッシュ＆選択中曲の自動同期 |
| `customSongCache.cs` | **C4-2 完了**。`CustomSongs/bpm_cache.json` への解析・手動調整結果（`fileName`, `fileSize`, `lastWriteUtcTicks`, `bpm`, `firstBeatOffset`, `confidence`）の JSON 永続化キャッシュ |
| `customSongPreviewer.cs` | **C4-2 完了**。`AudioSettings.dspTime` 同期＋2 ボイス交互スケジューリングによるクリック音付きストリーミング試聴コンポーネント（48kHz 手続き生成クリック音、試聴中のリアルタイム `UpdateTempo` 反映、停止・破棄時の動的 `AudioClip` 解放） |
| `menu/titleMenu.cs` | **C0 完了**。`protoTitle.unity` の `ManuManager` 用。`Unity UI (uGUI)` ベースのタイトルメニュー制御（`Main` / `MusicImport` / `Options` パネル切替、マウス・矢印キー・`W/S`・パッド対応、本編遷移・終了） |
| `menu/musicInportMenu.cs` | **C3・C4-2 完了**（**注意: ファイル名・クラス名は `musicInportMenu`**）。`protoTitle.unity` の `importPanel` 用 UI 制御（ファイル追加・フォルダ開く・再スキャン・前後曲移動・本編セット／デフォルト戻し、`bpmAnalyzer.AnalyzeAsync` による非同期自動解析、BPM ×2/÷2/±1・拍頭 ±10ms 手動微調整、メトロノーム付き試聴制御） |
| `pauseMenu.cs` | **C0 完了**。`prototype.unity` 用。`Esc` / `Start` で開閉し、`Resume` または `protoTitle` シーンへ戻るシステムメニュー（`dspTime` 同期を崩さないリアルタイムメニュー方式） |
| `targetLock.cs` | **D1 完了**。`T`／ミドルクリック／右スティック押し込みで対象ロック ON/OFF、右スティック左右（`←/→`・ホイール）で方向別対象切替、撃破時自動切替・距離解除・空振り時カメラリセット |

### 6.1 直近の状態（2026-12-15 時点）
- **C1 / C5（楽曲管理＆エディタ一括解析）完了（2026-12-11）**: `songData`・`songManager`・`beatClock.OnSongChanged`・`enemyAttacker.HandleSongChanged` 実装済み、`Assets/songs/` に 3 曲作成・動作確認済み。
- **C3（カスタム曲インポート＆ストリーミング再生）完了（2026-12-13）**: `protoTitle.unity` の `importPanel` から `.wav` / `.ogg` を追加・選択し、`prototype.unity` で `DownloadHandlerAudioClip.streamAudio = true` によるストリーミング再生を確認済み。
- **C4-2（カスタム曲自動 BPM 解析・JSON キャッシュ・手動微調整＆試聴 UI）完了（2026-12-14〜15）**: `customSongCache`・`customSongPreviewer`・`musicInportMenu` 拡張を実装し、ビルドを見据えた `UnityEditor` 系 `using` 削除・`LastWriteTimeUtc` 修正・`UpdateUI()` 修正まで完了済み。
- **C2（高 BPM 時の刻み倍化・HUD 連動の実機確認）完了（2026-12-15）**: M4（曲・BPM フェーズ）の全タスクが完了。
- **T-URP（URP 17.7.0 移行）完了（2026-12-15）**: `com.unity.render-pipelines.universal` 17.7.0（および `com.unity.visualeffectgraph` 17.7.0）を導入し、`Assets/Settings/AcRhythm_URP.asset` 設定・`ground_proto.mat` および `prototype.unity` のマテリアル変換を完了（コミット `0a0d03c`）。次は **M5（`P-Hit1`：仮武器モデル＆プレイヤー武器コライダー当たり判定）** に進む。

## 7. 既知の問題・軽微な修正メモ

- **命名の揺れ（引き継ぎ時の注意点・既存名に合わせて参照すること）**:
  - プロジェクト名・フォルダ名: `AcRythm`（現状維持）
  - `customSongSession.cs` 内のクラス名は **`customSongsSession`**（`s` あり）、フォルダプロパティは `customSongFolder`（`s` なし）、開くメソッドは `OpenCustomSongFolder()`（`s` なし）
  - インポートメニューのファイル名・クラス名は **`musicInportMenu`**（`n`）
  - `protoTitle.unity` のメニュー管理オブジェクト名は **`ManuManager`**
- **修正済みを確認したもの**:
  - `statusHud.cs` の `using UnityEditor.UI;`・`using System.Data.SqlTypes;` 削除およびロックマーカー下／左目盛りタイポ修正（2026-12-11 確認）
  - `targetLock.cs` の右スティック中立リセット `stickResetThreshold` 追記（2026-12-11 確認）
  - `customSongCache.cs`・`customSongPreviewer.cs`・`musicInportMenu.cs` の不要な Editor 系 `using` 削除、`#else` クラス名修正、`LastWriteTimeUtc` 修正、`songManager.cs` の未使用 `using Unity.Localization;` 削除（2026-12-15 確認）
  - `musicInportMenu.cs` の `UpdateUI()`（`else` → `if (detailText != null)`）および誤字（「カスタム局」→「カスタム曲」）修正（2026-12-15 確認・コミット `0a0d03c`）
- `combatSfx.cs`: 2 行目に未使用の `using System.ComponentModel.Design.Serialization;` あり（動作・ビルド影響なし）。
- 同じ拍に複数の敵が同時着弾したときのパリィ優先対象は、敵の空間当たり判定（`P-Hit2`）実装時にあわせて整理予定。

## 8. マイルストーンとロードマップ

### 8.1 マイルストーン達成状況（現在地）

| マイルストーン | 概要 | 状態 |
|---|---|---|
| **M1: コア戦闘プロトタイプ（A1〜A4）** | dspTime 同期の拍時計、敵の構え／攻撃パターン実行、攻撃・ガード・パリィ・崩れ・致命攻撃、拍レーン＆HP バー HUD、2D/3D 仮 SE | **完了** |
| **M2: 確定 5 武器システム（W1〜W7）** | 入力基盤、`weaponData` 設計、射程リング可視化、直剣・短剣・盾剣（押しカウンター）・太刀（離し居合カウンター）・大剣（サブチャージ＋強靭） | **完了** |
| **M3: 基本シーン導線＆ロックオン（C0・D1・T-U67）** | `protoTitle` ⇄ `prototype` の Unity UI 双方向メニュー遷移、ターゲットロック＆左右対象切替、Unity 6.7 LTS アップデート＆影響調査 | **完了** |
| **M4: 楽曲・BPM 解析・カスタム曲機能（C1〜C5）** | BPM／拍頭オフセット自動解析コア、`songData`＆本編楽曲遷移、カスタム曲 `wav`/`ogg` インポート＆ストリーミング再生、自動解析・JSON キャッシュ・手動微調整＆試聴 UI、高 BPM 時の刻み倍化・HUD 連動確認 | **完了** |
| **M4.5: URP 移行（T-URP）** | 非推奨となった Built-in RP から **URP 17.7.0（Universal Render Pipeline）** へ移行、`AcRhythm_URP` 設定、既存マテリアル／シーンの変換 | **完了** |
| **M5: 仮武器モデル＆プレイヤー・敵の空間当たり判定（P-Hitbox）** | **【次フェーズ】** 仮の武器モデル制作、プレイヤー武器コライダーによる攻撃当たり判定、敵の攻撃モーション＆攻撃コライダー当たり判定への移行 | **次（未着手）** |
| **M6: 手触り・バランス調整＆追加武器（B・W8）** | 遅延オフセット設定、パリィ／カウンター窓・ダメージ倍率・崩れ時間の実機調整、追加武器案（曲剣・槌・大槌等） | **未着手** |
| **M7: ゲーム本編への拡張（D2〜D5）** | 回避等の追加アクション、本番 3D モデル・アニメーション統合、雑魚 3 種・中ボス・星雲モチーフ大ボス 4 体、拠点／武器生産強化・ステージ進行 | **未着手** |

### 8.2 完了済みタスク記録（内容と完了状況）

> ルール 8 に基づき、完了したタスクは「実装内容」と「完了した旨（日付）」をここに記録する。

| タスク | 実装内容 | 完了状況 |
|---|---|---|
| **A1: 敵の攻撃パターン基盤** | `beatTime`（1 拍=480 ティック、3 連符対応）、`attackPattern`（構え `windups` と着弾 `attacks` の別リスト管理）、`enemyAttacker` による dspTime 実行・パリィ中断・小節グリッド復帰を実装 | **完了**（2026-11） |
| **A2: 敵の共通窓口** | 抽象基底クラス `enemyBase`（`all` リスト、HP、dspTime ベースの崩れ `staggerEndDsp`、致命受付、撃破処理）と仮実装 `dummyCombat`、射程内の最近接ターゲット検索を実装 | **完了**（2026-11） |
| **A3: プレイヤー HP と被弾・防御** | `playerCombat` に最大 HP、通常被弾（100%）、ガード軽減（30%）、パリィ成功（0%＋敵崩れ）、HP 0 での `Down` 状態を実装 | **完了**（2026-11） |
| **W1: 入力クラスの分離・整理** | `[DefaultExecutionOrder(-10)]` の `playerInput` と `inputButton`（`held` / `pressed` / `released` / `pressDsp` / `releaseDsp`）を作成し、デバイス入力読み取りを一元化 | **完了**（2026-11） |
| **W2: 武器データ ScriptableObject** | `weaponData`（`Tap` / `Hold` / `SubCharge`、最短入力間隔による刻み倍化 `GetEffectiveBeats`、攻撃距離・倍率、カウンター窓、サブチャージ設定）を実装し、確定 5 武器アセットを作成 | **完了**（2026-11） |
| **W2.5: 攻撃射程の可視化** | `weaponRangeView`（`LineRenderer`）で現在武器の射程リングをプレイヤー足元に描画し、敵が射程内に入ると色が変化する視覚フィードバックを実装 | **完了**（2026-11） |
| **W3: 直剣（1 拍ホールド）** | 押す瞬間と離す瞬間の重み付きタイミング評価による `Hold` 攻撃、武器ごとのパリィ可否判定、将来のコライダー移行に向けた `ApplyAttackHit` 分離を実装 | **完了**（2026-11） |
| **W4: 短剣（8 分タップ連打）** | `Tap` 系武器の先行チェーン受付（`chainReadyDsp`）と同一刻みでの二重判定防止（`lastTapTargetBeat`）を実装 | **完了**（2026-11） |
| **W5: 盾剣（半拍ホールド＋押しカウンター）** | ホールド開始時刻と敵着弾の差分で成立する `OnPress` カウンター（被ダメ軽減＋離し攻撃へのカウンター倍率適用）および武器別タイミング厳しさ倍率 `timingWindowMul` を実装 | **完了**（2026-12） |
| **W6: 太刀（1 拍ホールド＋離し居合カウンター）** | ホールド解放を着弾に合わせた `OnRelease` 居合カウンターを実装（早離し猶予分だけ `LateUpdate` で着弾を待ってから通常攻撃／居合カウンターを確定する遅延解決方式） | **完了**（2026-12） |
| **W7: 大剣（サブチャージ攻撃）** | サブ入力保持中に拍に合わせて主攻撃で最大 3 段階パワー蓄積、チャージ中の被ダメ 0.8 倍＆強靭（`subChargePoise`）耐性、拍頭に合わせた解放ボーナス（最大 1.5 倍）を実装 | **完了**（2026-12） |
| **A4: HUD・HP バー・判定ポップ・2D/3D 効果音** | `beatHud`（収束拍バー・4 拍アクセント・武器サブ拍・判定ポップ）、`statusHud`（ソウル風プレイヤー HP＋敵頭上追従 HP＋遅延減少アニメ＋崩れゲージ＋チャージ段階）、`combatSfx`（2D/3D 切替＋仮音自動生成）を実装しプロトタイプ A 完成 | **完了**（2026-12-04） |
| **C4-1: BPM・拍頭オフセット自動解析コア** | 純 C# の `bpmAnalyzer`（2 帯域対数フラックス＋非バイアス自己相関高調波コム＋0.02BPM 位相折り畳み＋4 拍ダウンビート推定、同期／非同期対応）と `beatClock.PlaySong` / `AnalyzeCurrentClip` を実装 | **完了**（2026-12-04） |
| **C0: タイトルメニュー＆本編ポーズメニュー導線** | `Unity UI (uGUI)` を用いた `protoTitle.unity`（`titleMenu.cs`: Main / MusicImport / Options 切替）と `prototype.unity` のリアルタイムメニュー（`pauseMenu.cs`: Resume / Title 遷移、矢印・`W/S`・パッド対応、メニュー中の戦闘・移動・カメラ入力ロック）を実装 | **完了**（2026-12-08） |
| **D1: ターゲットロック機能** | `targetLock.cs`（`T`／ミドルクリック／右スティック押し込みで ON/OFF、右スティック左右・`←/→`・ホイールでの方向別ターゲット切替、撃破時自動切替、距離解除、空振り時カメラリセット）と `followCamera`・`playerMove`（正対ストレイフ）・`playerCombat`（対象優先）・`statusHud`（十字ロックマーカー）の連携を実装 | **完了**（2026-12-11） |
| **T-U67: Unity 6.7 LTS 最新仕様・影響・非推奨事項の調査** | Unity `6000.7.0f1`（6.7 LTS）の新機能、本作への好影響（LTS 長期保守、ストリーミング再生＋事前解析分離の適合、`MethodReload`、URP の `SCGI` 等）・注意点（現プロジェクトが非推奨の Built-in RP である点、Obsolete API のエラー昇格）・サポート終了 API 一覧（`GetInstanceID` → `GetEntityId`、Enlighten GI 最終版、旧 Audio/TMP API 等）を調査し、セクション 3.2 に技術リファレンスとして記録 | **完了**（2026-12-11） |
| **C1 / C5: 内蔵曲 `songData`＆本編楽曲遷移管理** | `songData.cs`（曲情報・BPM・`firstBeatOffset`・`[ContextMenu]` によるエディタ解析／2倍／半分補正、`Assets/songs/` に 3 曲作成）と `songManager.cs`（フェードアウト遷移、`M` キーデバッグ切替、`TransitionToCustom`）、`beatClock.OnSongChanged` と `enemyAttacker.HandleSongChanged` による曲切替時の拍グリッド再同期を実装 | **完了**（2026-12-11） |
| **C3: カスタム曲インポート＆ストリーミング再生** | `customSongSession.cs`（`customSongsSession`・`customSongEntry`、`CustomSongs` フォルダ管理、`.wav`/`.ogg` スキャン＆コピー、`UnityWebRequestMultimedia.GetAudioClip`＋`DownloadHandlerAudioClip.streamAudio` 読み込み）、`menu/musicInportMenu.cs`（`protoTitle.unity` `importPanel` UI）、`songManager.cs` の起動時カスタム曲ストリーミング読み込み＆フォールバック再生・破棄時 `AudioClip` 解放を実装 | **完了**（2026-12-13） |
| **C4-2: カスタム曲自動 BPM 解析・JSON キャッシュ・手動微調整＆試聴 UI** | `customSongCache.cs`（`CustomSongs/bpm_cache.json` によるファイルサイズ＋`LastWriteTimeUtc` 照合キャッシュ）、`customSongPreviewer.cs`（`dspTime` 同期＋2 ボイス交互スケジューリングのメトロノーム付きストリーミング試聴・リアルタイムテンポ反映）、`menu/musicInportMenu.cs` 拡張（`bpmAnalyzer.AnalyzeAsync` 非同期自動解析、BPM ×2/÷2/±1・拍頭 ±10ms 微調整、`detailText` 表示）およびビルド向けクリーンアップを実装 | **完了**（2026-12-15） |
| **C2: 高 BPM 時の刻み倍化・HUD 連動確認** | 高 BPM（`minIntervalMs = 150ms` 下回り時）に `weaponData.GetEffectiveBeats` による刻み自動倍化（8 分→4 分）と `beatHud.GetSubdivision` による裏拍サブバー表示切替・攻撃タイミング判定が連動して動作することを実機確認し、M4 全タスクを完了 | **完了**（2026-12-15） |
| **T-URP: URP（Universal Render Pipeline）移行** | `com.unity.render-pipelines.universal` 17.7.0（および `com.unity.visualeffectgraph` 17.7.0）導入、`Assets/Settings/AcRhythm_URP.asset`・`AcRhythm_URP_Renderer.asset` 作成、Graphics/Quality 設定切替、`Render Pipeline Converter` による `ground_proto.mat` と `prototype.unity` 既存マテリアルの URP 変換を完了 | **完了**（2026-12-15） |

### 8.3 今後のロードマップ（未完了タスク一覧・実行順）

| 順序 | 区分 | タスク ID | 内容 | 状態 |
|---|---|---|---|---|
| **1** | **仮武器＆当たり判定** | **P-Hit1** | **仮の武器モデル制作とプレイヤー武器の当たり判定実装**: 武器種ごとのスケール基準（グリップ原点・全長 `0.4〜2.0m`）に沿った仮武器モデル＆簡易スイング表現を作成し、距離判定（`ApplyAttackHit`）から**武器コライダーによる空間ヒット判定**（1 振り中の多重ヒット防止付き）へ移行 | **次** |
| **2** | | **P-Hit2** | **敵の攻撃モーション（仮武器）と空間当たり判定の実装**: 現在の「着弾時刻に距離無関係で `ReceiveAttack` を呼ぶ仮仕様」から、**敵の仮攻撃モデル動作＋攻撃コライダーによる空間当たり判定**へ移行（範囲外への回避が機能するようにし、パリィ遅押し猶予 `parryLateTolerance` とも両立させる） | 未着手（P-Hit1 に続けて実施） |
| **3** | **武器追加・調整（W8 / B）** | **W8** | 追加武器案（曲剣：3 連符 3 連タップ、槌：2 拍ホールド＋崩し、大槌：4 拍ホールド、双剣の採否）の仕様確定と実装 | 未着手 |
| **4** | | **B1 / B2** | 音声／入力オフセット補正（`optionsPanel` 連携）およびパリィ窓・カウンター窓・各武器倍率・崩れ拍数の実機チューニング | 未着手 |
| **5** | **本編拡張（D）** | **D2** | プレイヤーの回避（ローリング／ステップ）やスタミナ等のアクション拡張の要否検討・実装 | 未着手 |
| **6** | | **D3** | 本番 3D キャラクター／武器モデル・アニメーション統合 | 未着手 |
| **7** | | **D4 / D5** | 敵 AI（移動・間合い取り）と雑魚 3 種・中ボス 1 種・星雲モチーフ大ボス 4 体、拠点（武器生産・強化）・エンディング分岐基盤 | 未着手 |

## 9. 未決事項（ユーザーと詰める）

- プレイヤーの回避アクション（ローリング／ステップ等）やスタミナゲージを入れるか
- 槌・大槌・曲剣の数値、パリィ可否、通常攻撃力、硬直、崩し／ガード破りの扱い、双剣の採否
- ホールド系の押し・離しの重み（初期 0.5 / 0.5。武器ごとに変えるか）
- 最短入力間隔の値（150ms は案。遊んで決める）
- 同拍に複数の敵が攻撃した場合のパリィ優先（ロックオン中の敵を優先する案）

## 10. 成果物・参考ファイル

- `/home/claude/weapon_rhythm_design.xlsx` — 武器設計まとめ（シート: 武器一覧／譜面／パラメータ／BPM換算／共通ルール／決定・未決／ロードマップ）。
- `Assets/Scenes/protoTitle.unity` — タイトルメニューシーン（`Main` / `MusicImport` / `Options`）。
- `Assets/Scenes/prototype.unity` — 戦闘プロトタイプ本編シーン。
- `Assets/Weapons/` — 確定 5 武器の `weaponData` アセット群。
- `Assets/songs/` — 内蔵テスト曲の `songData` アセット群（3 曲）。
- `Assets/Settings/AcRhythm_URP.asset` — URP レンダリングパイプライン設定アセット。

## 11. 引き継ぎ時の最初の一手

1. ユーザーが発言したら、**必ず最初に `kuri's_Workspace` ブランチの `AcRythm` フォルダ内の最新スクリプト・シーンファイルを読み取り専用で確認する**。
2. セクション 7 に記載の軽微な修正メモ・命名の揺れを確認しつつ、ユーザーが指定した次タスク（現在は M5: `P-Hit1`）に着手する。
3. タスクが完了するたびに、**許可を待たず自動で、実装した内容と完了した旨（日付入り）をセクション 8.2 に追記し、セクション 6・7・8.1・8.3 を過不足なく更新する**。

---

## 12. 世界観・ストーリー設計（2026-12-02 時点・検討中）

本タイトル決定および 3D モデル制作に向けた世界観・ストーリーの骨格。`AcRhythm` は仮タイトル。

### 12.1 基本方針・ビジュアルトーン
- **制作規模・表現**: インディー小規模制作のため、キャラクター・フィールドは**デフォルメ表現**を前提とする。
- **ルック・シェーダー方針（確定）**: **輪郭線なしのスタイライズド 3D PBR 調**（面取りのあるロー〜中ポリ造形＋マットな石・錆びた金属・発光体の柔らかい陰影で魅せる方向性。輪郭線ありトゥーンは不採用）。
- **雰囲気のベース**: **『黄昏のからくり廃墟 × 切ない童話 SF』**（落ち着いた色数と発光色のコントラスト、シルエットで魅せる方向性）。
- **物語の深み・参照軸**:
  - **ダークソウル／エルデンリング的要素**: 神話的な歴史の厚み、武器・素材・遺品などの断片的な情報（フレーバーテキスト）から真実が浮かび上がる語り口。
  - **ブラッドボーン的要素**: **「上位者（コズミックホラー）」の部分のみ**を取り入れる（血や獣狩り要素は入れない）。
  - **クトゥルフ神話的要素**: 人知を超えた宇宙的存在（『大いなるもの』）、太古の遺物、宇宙的無関心・認知による畏怖。
- **デフォルメ造形での対比（案）**:
  - 通常の機械生命体・廃墟: 錆びた鉄・真鍮・歯車・ぜんまいなどレトロなからくり意匠。
  - 『大いなるもの』の遺物・終盤ボス: 黒曜石の暗色＋蒼白／紫の発光、浮遊する幾何学リング、単眼レンズなど異質な意匠。

### 12.2 世界観・神話の骨格
- **基本構図**: 荒廃した世界で、**主人公は人間、敵は機械生命体**。
- **『大時計塔』と『大調律』**:
  - かつて人類は、**『大いなるもの』の遺物**を用いて**『大時計塔』**を建造した。
  - 大時計塔は**宇宙からの鼓動を刻む受信機**のような存在であり、そこから発せられる律動が**『大調律』**として世界に行き渡っていた。
- **大調律が人類に与えていた影響（光と影・案）**:
  - **表（恩恵）**: 大調律は人類に高度なからくり技術・機械文明の**叡智**をもたらし、繁栄を支えていた。
  - **裏（支配）**: その叡智と繁栄は、実は『大いなるもの』による支配・誘導と表裏一体であり、人類は無自覚のうちに支配下に置かれていた。
- **破局と機械生命体の狂気**:
  - あるとき**『大いなるもの』からの受信が途絶えた**ことで大調律は停止し、機械生命体は狂った。
  - 機械生命体はそれぞれ**固有の動作周期**を持っており、これがゲーム内の攻撃リズムを生み出している（前半は素直な拍子、遺物や上位存在に近いボスほど 3 連符・変拍子・ポリリズムなど異質なリズムになる案）。
- **武器の生産・強化**:
  - 主人公は機械生命体を倒すことで素材を得、武器の生産・強化を行う。

### 12.3 世界の主要勢力
世界には複数の勢力が存在する。現在確定している主要勢力は以下の 2 つ：

1. **上級民族（主人公の出身勢力）**
   - 大調律によって叡智を得て繁栄した勢力。
   - 大調律が突然止まってしまったことに困惑し、大調律の再生に向けて動いている。
   - 再生に向けてこれまで何人もの人材を派遣しているが、その道は険しく達成できていない。
2. **宗教民族（簒奪エンドに大きく関わる必須勢力）**
   - 『大いなるもの』の存在を認知しており、**その影響を逸らす（遮断・抵抗する）ための技術**を持つ民族。
   - **土着の神**を信仰しており、この神の恩恵を受けた「物」や「人」は、『大いなるもの』の影響に対して抵抗することができる。

### 12.4 主人公の設定と旅の目的
- **立場**: 上級民族から大調律再生のために派遣された人材。1 人目ではなく、以前にも何人も派遣されている（フィールドに先遣隊の遺品や痕跡を配置する想定）。
- **大目的（表のゴール）**: 大時計塔の最上階へ辿り着き、大調律を再生すること（大調律の再生によって得られるメリット、もしくは本当はなくともそのメリットを信じて向かう）。
- **小目的**: 世界各地の大型機械生命体などから**『大共振核』**を集めること。
- **キャラクター性の演出**: ゲーム中は個性がない（無口・無個性な）主人公のように描かれつつ、**最後の選択（特に簒奪エンド）で主人公の隠された『野心』が垣間見える**構成にする。

### 12.5 エンディング構成（3 種・確定方針）
1. **従属エンド（ノーマルエンド）**
   - 集めた大共振核を捧げて本来の「大調律」を再生する。
   - 人類は変わらず『大いなるもの』の支配下となる。
2. **停止エンド（トゥルーエンド）**
   - 集めた大共振核のエネルギーを使って大時計塔を破壊する。
   - 人類を『大いなるもの』の支配下から解放する。
3. **簒奪エンド（条件付き隠しエンド）**
   - ゲームプレイ中に複数の資料やイベント（宗教民族・土着の神に関連）をこなしてフラグを立てないと選択できない。
   - キーアイテム（土着の神の恩恵により『大いなるもの』の影響を逸らす秘具など）を大時計塔の玉座で使用することで、**主人公がすべての機械生命体を従えるようになる**。

### 12.6 敵（機械生命体）のデザイン方針（2026-12-04 更新）
- **モデル総数（モデラー負担軽減のため全 8 モデル構成）**:
  - **雑魚キャラ**: 3 種類（基本人型・小型素早型・重装型）
  - **中ボス**: 1 種類（同じ見た目を使い回し。Unity 側で布の色・星座サイン・武器差し替え等でバリエーション）
  - **大ボス**: 最大 4 体
- **サイズ・頭身方針**:
  - **強めのデフォルメ頭身**（フィールドの主人公と揃えた 2.5〜3.5 頭身前後のミニチュア・コンパクト造形）。
  - **ボスだからと言って無理にサイズを大きくしない**（プレイヤー `1.7〜1.8m` に対し、全身と構えがカメラ内に収まり近接リズム戦がやりやすい人型〜やや大きめサイズ `1.8〜3.2m` 程度を基本とする）。
- **全体モチーフと視覚的進化のグラデーション**:
  - 共通モチーフ: **布（法衣・マント・リボン）、星座のサイン、機械パーツ（球体関節・真鍮フレーム・リベット・歯車）**。※時計の要素（文字盤など）は控えめに留める。
  - 強くなるほど**「黒曜石に深い青の星空のような輝き」**で構成されるようになり、機械よりも有機的な宇宙生命体っぽい見た目へ寄っていくが、**ボスでも機械フレーム・関節・留め具などの機械要素を少し残す**。
  - **動力源コア（大共振核）**: ボスには必ず**動力源となる光るコア**（真鍮の機械枠・リングに収まった発光コア）を視認できる位置に配置する。
  - **大ボス 4 体のモチーフ（4 種の星雲）**:
    1. 『創造の柱（わし星雲）』モチーフ
    2. 『バタフライ星雲』モチーフ
    3. 『星雲の隠者（フードを被った人影星雲）』モチーフ
    4. 『らせん星雲（神の目）』モチーフ

### 12.7 世界観・ストーリーの今後の未決事項
- 本タイトルの決定
- 各種固有名詞の命名（上級民族・宗教民族・土着の神・大時計塔・大共振核・大調律などの正式名称）
- 主人公（および上級民族）が大調律再生に向かう具体的なメリット（旅の動機）の詳細化
- 土着の神のモチーフと、宗教民族のイベント／資料・キーアイテムの具体案
- 拠点（武器の生産・強化を行う場所）および NPC の有無・設定
- 3D モデル制作に向けた主人公・敵（通常／ボス）・武器の具体的なデザインメモ作成
