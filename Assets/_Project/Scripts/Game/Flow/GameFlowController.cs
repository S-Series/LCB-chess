using System;
using LCBChess.Core.Combat;
using LCBChess.Core.Data;
using LCBChess.Core.Run;
using LCBChess.Game.UI;
using LCBChess.Game.View;
using UnityEngine;

namespace LCBChess.Game
{
    /// <summary>
    /// 한 판(런)을 돌리는 컴포넌트. 규칙은 전부 Core의 RunSession에 있고, 여기서는
    /// 입력을 RunSession에 넘기고, 전투 시뮬레이션을 시간에 맞춰 진행시키고, 화면에 변화를 알린다.
    ///
    /// 씬의 빈 오브젝트에 이 컴포넌트 하나만 붙이고 Play를 누르면 된다.
    /// 보드, 유닛 표시, HUD는 씬에 없으면 알아서 만든다.
    /// </summary>
    public sealed class GameFlowController : MonoBehaviour
    {
        // 프레임이 크게 밀렸을 때 한 프레임에 몰아서 돌릴 최대 틱 수(1배속 기준)
        private const int MaxStepsPerFrame = 8;

        [SerializeField, Tooltip("데이터 에셋 목록. 비워 두면 코드에 들어 있는 기본 콘텐츠로 돈다.")]
        private ContentDatabase database;
        [SerializeField, Tooltip("0이면 시작할 때마다 새 시드를 쓴다. 0이 아니면 그 값으로 고정해서 같은 판을 재현한다.")]
        private uint fixedSeed;
        [SerializeField, Min(0f), Tooltip("전투가 끝난 뒤 정산으로 넘어가기 전에 기다리는 시간(초).")]
        private float combatEndDelay = 1.2f;
        [SerializeField, Tooltip("씬에 보드와 HUD가 없으면 자동으로 만든다.")]
        private bool createMissingViews = true;

        private float _accumulator;
        private float _endTimer;
        private uint _restartCount;

        public ContentDatabase Database => database;
        public GameContent Content { get; private set; }
        public RunSession Run { get; private set; }
        /// <summary>전투 재생 속도 배율. 1 또는 2.</summary>
        public int CombatSpeed { get; private set; } = 1;

        /// <summary>런의 상태가 바뀔 때마다. 화면은 이때 RunSession을 다시 읽어 그린다.</summary>
        public event Action StateChanged;
        public event Action<CombatSimulation> CombatStarted;
        /// <summary>전투가 정산됐을 때.</summary>
        public event Action<RoundResult> RoundFinished;
        /// <summary>조작이 규칙에 막혔을 때. 이유를 화면에 띄우는 용도.</summary>
        public event Action<ActionResult> ActionFailed;

        private void Awake()
        {
            Content = database != null ? database.BuildContent() : DefaultContent.Create();

            var problems = Content.Validate();
            for (int i = 0; i < problems.Count; i++) Debug.LogWarning("[LCB Chess] 데이터 문제: " + problems[i], this);

            StartNewRunInternal();
            if (createMissingViews) EnsureViews();
        }

        private void Start()
        {
            StateChanged?.Invoke();
        }

        private void EnsureViews()
        {
            BoardView board = FindAnyObjectByType<BoardView>();
            if (board == null)
            {
                var boardObject = new GameObject("Board");
                boardObject.transform.position = new Vector3(0f, 1.45f, 0f);
                board = boardObject.AddComponent<BoardView>();
            }
            board.Configure(Run.Board, Content.Economy.benchSize);

            BoardPresenter presenter = FindAnyObjectByType<BoardPresenter>();
            if (presenter == null) presenter = new GameObject("Board Presenter").AddComponent<BoardPresenter>();
            presenter.Initialize(this, board);

            GameHud hud = FindAnyObjectByType<GameHud>();
            if (hud == null) hud = new GameObject("HUD").AddComponent<GameHud>();
            hud.Initialize(this, presenter);

            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.orthographic = true;
                mainCamera.orthographicSize = 8f;
                mainCamera.transform.position = new Vector3(0f, 0f, -10f);
                mainCamera.backgroundColor = new Color(0.09f, 0.1f, 0.13f);
            }
        }

        private void StartNewRunInternal()
        {
            uint seed = fixedSeed != 0 ? fixedSeed : unchecked((uint)Environment.TickCount + _restartCount * 7919u);
            if (seed == 0) seed = 1;
            _restartCount++;
            Run = new RunSession(Content, seed);
            _accumulator = 0f;
            _endTimer = 0f;
            Debug.Log("[LCB Chess] 새 런 시작. 시드 " + seed);
        }

        private void Update()
        {
            if (Run == null || Run.Phase != RunPhase.Combat || Run.Combat == null) return;

            CombatSimulation combat = Run.Combat;
            if (!combat.IsFinished)
            {
                float tickLength = 1f / Content.Rules.ticksPerSecond;
                _accumulator += Time.deltaTime * CombatSpeed;

                int limit = MaxStepsPerFrame * CombatSpeed;
                int steps = 0;
                while (_accumulator >= tickLength && !combat.IsFinished && steps < limit)
                {
                    combat.Step();
                    _accumulator -= tickLength;
                    steps++;
                }
                if (steps == limit) _accumulator = 0f;
                return;
            }

            _endTimer += Time.deltaTime;
            if (_endTimer < combatEndDelay) return;

            _endTimer = 0f;
            _accumulator = 0f;
            if (Run.FinishCombat() == ActionResult.Ok)
            {
                RoundResult result = Run.LastResult;
                Debug.Log("[LCB Chess] " + Run.Floor + "층 전투 결과: " + result.Outcome + ", 받은 피해 " + result.DamageTaken + ", 수입 " + result.TotalIncome + ", 남은 체력 " + Run.Player.Health);
                RoundFinished?.Invoke(result);
                StateChanged?.Invoke();
            }
        }

        /// <summary>전투가 얼마나 진행됐는지(초). 남은 시간 표시에 쓴다.</summary>
        public float CombatElapsedSeconds => Run != null && Run.Combat != null ? Run.Combat.Tick / (float)Content.Rules.ticksPerSecond : 0f;

        // ---------------------------------------------------------------- 조작

        private bool Report(ActionResult result)
        {
            if (result == ActionResult.Ok)
            {
                StateChanged?.Invoke();
                return true;
            }

            ActionFailed?.Invoke(result);
            return false;
        }

        public bool ChooseNode(int index) => Report(Run.ChooseNode(index));
        public bool Reroll() => Report(Run.Reroll());
        public bool BuyXp() => Report(Run.BuyXp());
        public bool BuyFromShop(int slot) => Report(Run.BuyFromShop(slot));
        public bool Sell(SlotRef slot) => Report(Run.Sell(slot));
        public bool Move(SlotRef from, SlotRef to) => Report(Run.Move(from, to));
        public bool ChooseReward(int index) => Report(Run.ChooseReward(index));

        public bool StartCombat()
        {
            ActionResult result = Run.StartCombat();
            if (result != ActionResult.Ok)
            {
                ActionFailed?.Invoke(result);
                return false;
            }

            _accumulator = 0f;
            _endTimer = 0f;
            CombatStarted?.Invoke(Run.Combat);
            StateChanged?.Invoke();
            return true;
        }

        public void ToggleCombatSpeed()
        {
            CombatSpeed = CombatSpeed == 1 ? 2 : 1;
            StateChanged?.Invoke();
        }

        public void StartNewRun()
        {
            StartNewRunInternal();
            StateChanged?.Invoke();
        }

        // ---------------------------------------------------------------- 표시용 조회

        /// <summary>유닛을 그릴 색. 에셋에 색이 있으면 그 색, 없으면 소속에 따른 기본색.</summary>
        public Color GetUnitColor(string unitId)
        {
            if (database != null)
            {
                UnitDefinition definition = database.FindUnit(unitId);
                if (definition != null) return definition.color;
            }
            return VisualDefaults.UnitColor(Content.GetUnit(unitId));
        }

        public Color GetSynergyColor(string synergyId)
        {
            if (database != null)
            {
                SynergyDefinition definition = database.FindSynergy(synergyId);
                if (definition != null) return definition.color;
            }
            return VisualDefaults.SynergyColor(synergyId);
        }
    }
}
