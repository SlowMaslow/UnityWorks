using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ClimbUp.Tutorial
{
    /// <summary>
    /// Универсальный исполнитель TutorialSequence.
    /// Не знает ни о пэдах, ни о чекпоинтах, ни о троллинге — всё в данных.
    /// UI и подсветки создаются из редактируемых префабов.
    /// </summary>
    public class TutorialPlayer : MonoBehaviour
    {
        [Header("Sequence")]
        [SerializeField] private TutorialSequence sequence;

        [Tooltip("Если задано — туториал стартует с шага с этим id (полезно для прыжков через jumpToStepId).")]
        [SerializeField] private string startAtStepId;

        [Tooltip("Сразу пропустить туториал если completeFlag уже выставлен")]
        [SerializeField] private bool respectCompleteFlag = true;

        [Header("UI prefabs")]
        [SerializeField] private string mainCanvasName="Canvas";
        [SerializeField] private TutorialView viewPrefab;
        [SerializeField] private Canvas highlightCanvasPrefab;
        [SerializeField] private RectTransform highlightPrefab;
        [Header("Animation")]
        [SerializeField] private float pulseScaleUpDuration   = 0.6f;
        [SerializeField] private float pulseScaleDownDuration = 0.4f;
        [SerializeField] private float pulseMaxScale          = 1.35f;
        [SerializeField] private float dismissFadeDuration    = 0.4f;

        // ─── Runtime state ───────────────────────────────────────────────────
        public static TutorialPlayer Active { get; private set; }
        private RectTransform _ghost;
        private Text _dot;
        private float _gestureTime;
        private int       _currentIndex = -1;
        private TutorialStep _currentStep;
        private float     _autoAdvanceAt = -1f;
        private bool      _running;

        // Последовательное выполнение actions
        private int                                              _actionIndex   = 0;
        private System.Collections.Generic.List<TutorialAction>  _enteredActions
            = new System.Collections.Generic.List<TutorialAction>();

        // UI
        private GameObject    _panel;
        private Text          _hintText, _subText, _stepDots;
        private Canvas        _canvas;
        private Canvas        _ringCanvas;
        private Camera        _cam;
        // Активные подсветки (UI-элементы + цель из TutorialTarget)
        private System.Collections.Generic.List<ActiveHighlight> _activeHighlights
            = new System.Collections.Generic.List<ActiveHighlight>();

        private class ActiveHighlight
        {
            public StepHighlight cfg;
            public RectTransform rect;
            public Coroutine     pulse;
        }

        // ─── Unity ───────────────────────────────────────────────────────────
        private void Start()
        {
            // На всякий случай сбрасываем гейт ввода (статика могла остаться с прошлой сессии)
            TutorialInputGate.ResetAll();
            TutorialUIVisibility.Instance?.RestoreAll();

            if (sequence == null || LevelLoader.PendingLevel != 1) { enabled = false; return; }
            if (respectCompleteFlag && IsAlreadyComplete(sequence))
            {
                enabled = false;
                return;
            }

            Active = this;
            GameLanguage.Changed += RefreshText;
            _cam = Camera.main;
            var canvasGO = GameObject.Find(mainCanvasName);
            _canvas = canvasGO ? canvasGO.GetComponent<Canvas>() : FindFirstObjectByType<UIController>()?.GetComponent<Canvas>();
            if (_canvas) TutorialInputGate.MainCanvasName = _canvas.name;

            StartCoroutine(StartDeferred());
        }

        private IEnumerator StartDeferred()
        {
            while (BotLoadingView.LevelTransitionActive) yield return null;
            // Один кадр — чтобы LevelManager инстанциировал уровень и TutorialTarget'ы зарегистрировались
            yield return null;

            _ringCanvas = CreateRingCanvas();
            _ghost = BuildCheckpointIndicator(Color.white);
            _dot = _ghost.GetComponentInChildren<Text>();
            _dot.text = "●";
            _dot.raycastTarget = false;
            _ghost.gameObject.SetActive(false);
            BuildPanelUI();
            TutorialUIVisibility.Instance?.BindTutorial(_panel, _ringCanvas.gameObject);

            int startIdx = 0;
            if (!string.IsNullOrEmpty(startAtStepId))
            {
                int idx = sequence.FindIndexById(startAtStepId);
                if (idx >= 0) startIdx = idx;
            }

            _running = true;
            EnterStep(startIdx);
        }

        private void Update()
        {
            if (!_running || _currentStep == null) return;

            float dt = Time.unscaledDeltaTime;
            _currentStep.condition?.Tick(dt);

            // Тикаем активный action и продвигаем очередь
            if (_currentStep != null && _currentStep.actions != null && _actionIndex < _currentStep.actions.Length && _enteredActions.Count > 0)
            {
                var current = _enteredActions[_enteredActions.Count - 1];
                if (current != null && !current.IsDone)
                    current.Tick(dt);
                else
                {
                    _actionIndex++;
                    TryEnterNextAction();
                }
            }

            if (_autoAdvanceAt > 0 && Time.unscaledTime >= _autoAdvanceAt)
                Advance();

        }

        private void LateUpdate()
        {
            if (!_running || _currentStep == null) return;
            AnimateGesture();
            // Подсветки следуют за целями (с учётом offset на TutorialTarget)
            foreach (var h in _activeHighlights)
            {
                var tt = TutorialTarget.FindComponent(h.cfg.targetId);
                if (tt != null) MoveRingToWorld(h.rect, tt.WorldPosition);
            }
        }

        private void AnimateGesture()
        {
            var from = TutorialTarget.FindComponent(_currentStep.dragFrom);
            var to = TutorialTarget.FindComponent(_currentStep.dragTo);
            if (!from || !to || Input.GetMouseButton(0))
            {
                _ghost.gameObject.SetActive(false);
                _gestureTime = 0;
                return;
            }

            _gestureTime += Time.unscaledDeltaTime;
            float phase = Mathf.Repeat(_gestureTime, 2f);
            float progress = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, 1.38f, phase));
            float alpha = Mathf.Clamp01(phase * 6) * Mathf.Clamp01((1.7f - phase) * 5);
            var via = _currentStep.dragVia;
            Vector3 point;
            if (via != null && via.Length > 0)
            {
                float phaseAlongPath = progress * (via.Length + 1);
                int segment = Mathf.Min((int)phaseAlongPath, via.Length);
                var start = segment == 0 ? from.WorldPosition : to.WorldPosition + (Vector3)via[segment - 1];
                var end = segment == via.Length ? to.WorldPosition : to.WorldPosition + (Vector3)via[segment];
                point = Vector3.Lerp(start, end, phaseAlongPath - segment);
            }
            else
            {
                point = Vector3.Lerp(from.WorldPosition, to.WorldPosition, progress);
                point.y += .2f * Mathf.Sin(Mathf.PI * progress);
            }
            MoveRingToWorld(_ghost, point);
            _ghost.localScale = Vector3.one * (.28f * IndicatorScale);
            _dot.color = new Color(1, 1, 1, .9f * alpha);
        }

        private void RefreshText()
        {
            if (_currentStep == null) return;
            if (_hintText) _hintText.text = GameLanguage.Text(_currentStep.hintText, _currentStep.hintRu);
            if (_subText) _subText.text = GameLanguage.Text(_currentStep.subText, _currentStep.subRu);
            if (_subText && ClimbController.MobileControls)
            {
                if (_currentStep.id == "drag_blue")
                    _subText.text = GameLanguage.Text("Slide the left stick up and left.", "Левый стик — вверх и влево.");
                if (_currentStep.id == "drag_red")
                    _subText.text = GameLanguage.Text("Use the right stick.", "Веди правым стиком.");
            }
        }

        private void OnDisable()
        {
            if (Active != this) return;
            Active = null;
            GameLanguage.Changed -= RefreshText;
            TutorialUIVisibility.Instance?.RestoreAll();
        }

        private void OnDestroy()
        {
            ExitCurrentStep();
            TutorialInputGate.ResetAll();
            TutorialUIVisibility.Instance?.RestoreAll();
            if (CameraController.Instance != null)
                CameraController.Instance.ClearTemporaryTarget(0f);
            if (_panel)      Destroy(_panel);
            if (_ringCanvas) Destroy(_ringCanvas.gameObject);
        }

        // ─── Step lifecycle ──────────────────────────────────────────────────
        private void EnterStep(int index)
        {
            ExitCurrentStep();

            // Пропускаем шаги с поднятым skip-флагом
            while (index >= 0 && index < sequence.steps.Length)
            {
                var s = sequence.steps[index];
                if (s != null && !string.IsNullOrEmpty(s.skipIfFlagSet) && PlayerPrefs.HasKey(s.skipIfFlagSet))
                {
                    index++;
                    continue;
                }
                break;
            }

            if (index < 0 || index >= sequence.steps.Length)
            {
                Finish();
                return;
            }

            _currentIndex = index;
            _currentStep  = sequence.steps[index];

            if (!string.IsNullOrEmpty(_currentStep.setFlagOnEnter))
            {
                PlayerPrefs.SetInt(_currentStep.setFlagOnEnter, 1);
                PlayerPrefs.Save();
            }

            RefreshText();
            UpdateDots();

            // Подписываемся на condition
            if (_currentStep.condition != null)
            {
                _currentStep.condition.Reset();
                _currentStep.condition.OnCompleted += OnConditionCompleted;
                _currentStep.condition.Enter();
            }

            _autoAdvanceAt = _currentStep.autoAdvanceDelay > 0
                ? Time.unscaledTime + _currentStep.autoAdvanceDelay
                : -1f;

            ShowHighlights(_currentStep.highlights);

            // Сбрасываем очередь actions для нового шага — TryEnterNextAction
            // запустит первый action; следующий стартует в Update когда IsDone.
            _enteredActions.Clear();
            _actionIndex = 0;
            TryEnterNextAction();
        }

        /// <summary>Запускает следующий action в очереди (с пропуском null и мгновенно-завершённых).</summary>
        private void TryEnterNextAction()
        {
            if (_currentStep == null || _currentStep.actions == null) return;
            var arr = _currentStep.actions;
            while (_actionIndex < arr.Length)
            {
                var a = arr[_actionIndex];
                if (a == null) { _actionIndex++; continue; }
                a.Enter();
                _enteredActions.Add(a);
                if (!a.IsDone) return;  // ждём пока завершится через Tick
                _actionIndex++;          // мгновенный — сразу к следующему
            }
        }

        private void ExitCurrentStep()
        {
            if (_currentStep != null)
            {
                if (_currentStep.condition != null)
                {
                    _currentStep.condition.OnCompleted -= OnConditionCompleted;
                    _currentStep.condition.Exit();
                }
                // Откатываем все запущенные actions (только те у которых Enter был вызван)
                foreach (var a in _enteredActions)
                    a?.Exit();
                _enteredActions.Clear();
                _actionIndex = 0;
            }
            HideHighlights();
            _gestureTime = 0;
            if (_ghost) _ghost.gameObject.SetActive(false);
            _autoAdvanceAt = -1f;
        }

        private void OnConditionCompleted()
        {
            // Опционально выставляем флаг при выполнении condition (для троллинга и подобных веток)
            if (_currentStep != null && !string.IsNullOrEmpty(_currentStep.setFlagOnComplete))
            {
                PlayerPrefs.SetInt(_currentStep.setFlagOnComplete, 1);
                PlayerPrefs.Save();
            }

            // Если шаг помечен stopAfterComplete — НЕ продвигаемся.
            // Туториал просто останавливается в этой сессии; продолжение произойдёт после
            // game-restart, когда новый TutorialPlayer стартует и через skip-логику попадёт
            // на следующий валидный шаг.
            if (_currentStep != null && _currentStep.stopAfterComplete)
            {
                ExitCurrentStep();
                TutorialUIVisibility.Instance?.RestoreAll();
                if (_panel) _panel.SetActive(false);
                _running     = false;
                _currentStep = null;
                return;
            }

            Advance();
        }

        private static bool IsAlreadyComplete(TutorialSequence seq)
        {
            if (!string.IsNullOrEmpty(seq.completeFlag) && PlayerPrefs.HasKey(seq.completeFlag))
                return true;
            if (seq.additionalCompleteFlags != null)
                foreach (var f in seq.additionalCompleteFlags)
                    if (!string.IsNullOrEmpty(f) && PlayerPrefs.HasKey(f)) return true;
            return false;
        }

        public void Advance() => EnterStep(_currentIndex + 1);

        /// <summary>Внешний API — для шагов с ManualAdvanceCondition (например по кнопке).</summary>
        public void AdvanceManually() => Advance();

        /// <summary>Debug: сбрасывает completeFlag + дополнительные флаги и перезапускает туториал.</summary>
        public void DebugResetTutorial()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            TutorialUIVisibility.Instance?.RestoreAll();
            if (sequence != null)
            {
                if (!string.IsNullOrEmpty(sequence.completeFlag))
                    PlayerPrefs.DeleteKey(sequence.completeFlag);
                if (sequence.additionalCompleteFlags != null)
                    foreach (var f in sequence.additionalCompleteFlags)
                        if (!string.IsNullOrEmpty(f)) PlayerPrefs.DeleteKey(f);
                // Также чистим все флаги, упоминающиеся в шагах (skipIfFlagSet / setFlag*)
                if (sequence.steps != null)
                    foreach (var s in sequence.steps)
                    {
                        if (s == null) continue;
                        if (!string.IsNullOrEmpty(s.skipIfFlagSet))      PlayerPrefs.DeleteKey(s.skipIfFlagSet);
                        if (!string.IsNullOrEmpty(s.setFlagOnEnter))     PlayerPrefs.DeleteKey(s.setFlagOnEnter);
                        if (!string.IsNullOrEmpty(s.setFlagOnComplete))  PlayerPrefs.DeleteKey(s.setFlagOnComplete);
                    }
            }
            PlayerPrefs.Save();
            LevelLoader.PendingLevel = 1;
            // Перезагружаем активную сцену чтобы туториал стартовал заново
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEngine.SceneManagement.SceneManager.LoadScene(scene.name);
        }

        private void Finish()
        {
            Active = null;
            GameLanguage.Changed -= RefreshText;
            _running     = false;
            _currentStep = null;
            if (sequence != null && !string.IsNullOrEmpty(sequence.completeFlag))
            {
                PlayerPrefs.SetInt(sequence.completeFlag, 1);
                PlayerPrefs.Save();
            }
            // Полностью снимаем блокировки на финале — иначе UI/ввод останутся выключенными
            TutorialInputGate.ResetAll();
            TutorialUIVisibility.Instance?.RestoreAll();
            // Возвращаем камеру к игроку (на случай если последний шаг был CameraFocusAction)
            if (CameraController.Instance != null)
                CameraController.Instance.ClearTemporaryTarget(4f);
            StartCoroutine(DismissPanel());
        }

        private IEnumerator DismissPanel()
        {
            if (_panel == null) { enabled = false; yield break; }

            // Unity-null check + явное создание CanvasGroup.
            // ?? не дружит с Unity-fake-null, поэтому делаем if вручную.
            CanvasGroup group = _panel.GetComponent<CanvasGroup>();
            if (group == null) group = _panel.AddComponent<CanvasGroup>();

            if (group == null || dismissFadeDuration <= 0f)
            {
                if (_panel) _panel.SetActive(false);
                enabled = false;
                yield break;
            }

            float t = 0f;
            while (t < dismissFadeDuration)
            {
                if (group == null || _panel == null) break;
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(1f, 0f, t / dismissFadeDuration);
                yield return null;
            }

            if (_panel) _panel.SetActive(false);
            enabled = false;
        }

        // ─── Highlights ──────────────────────────────────────────────────────
        private void ShowHighlights(StepHighlight[] highlights)
        {
            if (highlights == null) return;
            foreach (var h in highlights)
            {
                if (h == null) continue;
                RectTransform rt = BuildCheckpointIndicator(h.color);
                var active = new ActiveHighlight { cfg = h, rect = rt };
                active.pulse = StartCoroutine(PulseRing(rt));
                _activeHighlights.Add(active);

                // Мгновенно поставим на цель, если она уже есть
                var target = TutorialTarget.FindComponent(h.targetId);
                if (target != null) MoveRingToWorld(rt, target.WorldPosition);
            }
        }

        private void HideHighlights()
        {
            foreach (var h in _activeHighlights)
            {
                if (h.pulse != null) StopCoroutine(h.pulse);
                if (h.rect != null) Destroy(h.rect.gameObject);
            }
            _activeHighlights.Clear();
        }

        // ─── UI build ────────────────────────────────────────────────────────
        private Canvas CreateRingCanvas() => Instantiate(highlightCanvasPrefab);

        private void BuildPanelUI()
        {
            if(_canvas==null || viewPrefab==null) return;
            var parent=_canvas.transform.Find("SafeArea");
            var view=Instantiate(viewPrefab,parent!=null ? parent : _canvas.transform);
            _panel=view.gameObject;
            if (ClimbController.MobileControls)
            {
                var panel = (RectTransform)view.transform;
                panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, 0);
                panel.anchoredPosition = new Vector2(0, 18);
            }
            _hintText=view.hint;_subText=view.subtitle;_stepDots=view.steps;
        }
        private RectTransform BuildCheckpointIndicator(Color fillColor)
        {
            var rect=Instantiate(highlightPrefab,_ringCanvas.transform);
            foreach(var graphic in rect.GetComponentsInChildren<Graphic>())
                graphic.color=graphic is Text ? new Color(fillColor.r,fillColor.g,fillColor.b,1) : fillColor;
            var outline = rect.GetComponentInChildren<Text>().gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.03f, .09f, .2f, .85f);
            outline.effectDistance = new Vector2(3, -3);
            return rect;
        }
        private void MoveRingToWorld(RectTransform ring, Vector3 worldPos)
        {
            if (ring == null || _cam == null) return;
            Vector3 sp = _cam.WorldToScreenPoint(worldPos);
            if (sp.z < 0f) { ring.gameObject.SetActive(false); return; }
            if (!ring.gameObject.activeSelf) ring.gameObject.SetActive(true);
            ring.position = new Vector3(sp.x, sp.y, 0f);
        }

        // The overlay uses screen pixels, independent of the HUD CanvasScaler.
        private static float IndicatorScale => Mathf.Max(.35f, Screen.height / 960f);

        private IEnumerator PulseRing(RectTransform ring)
        {
            while (ring != null && ring.gameObject.activeSelf)
            {
                float t = 0f;
                while (t < pulseScaleUpDuration)
                {
                    t += Time.unscaledDeltaTime;
                    if (ring) ring.localScale = Vector3.one * IndicatorScale * Mathf.Lerp(1f, pulseMaxScale, t / pulseScaleUpDuration);
                    yield return null;
                }
                t = 0f;
                while (t < pulseScaleDownDuration)
                {
                    t += Time.unscaledDeltaTime;
                    if (ring) ring.localScale = Vector3.one * IndicatorScale * Mathf.Lerp(pulseMaxScale, 1f, t / pulseScaleDownDuration);
                    yield return null;
                }
            }
        }

        private void UpdateDots()
        {
            if (_stepDots == null || sequence == null) return;
            int total = sequence.steps.Length;
            if (total == 0) { _stepDots.text = ""; return; }
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < total; i++)
            {
                sb.Append(i <= _currentIndex ? "● " : "○ ");
            }
            _stepDots.text = sb.ToString().TrimEnd();
        }

    }
}
