using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using DG333.Core;
using DG333.Events;
using DG333.Networking; // SceneInterface.Resolve (ไม่ได้ใช้ Mirror)

namespace DG333.Presentation
{
    /// <summary>
    /// HUD กลางของแมตช์: สถานะ/นับถอยหลัง, รอบที่ชนะของแต่ละผู้เล่น และข้อความแจ้งเตือน — View ล้วน ไม่รู้จัก Mirror
    /// อ่านสถานะผ่าน IMatchStateSource (แถบเลือด/Stamina อยู่ใน PlayerHUDView)
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        [Header("Data Source")]
        [Tooltip("Component ที่ implement IMatchStateSource (เช่น UM_GameStateManager) — ว่างไว้เพื่อให้ค้นหาในฉากอัตโนมัติ")]
        [SerializeField] private MonoBehaviour _matchSource;

        [Header("HUD Widgets")]
        [SerializeField] private Text _textState;
        [SerializeField] private Text _textScore;
        [SerializeField] private Text _textNotification;

        private IMatchStateSource _match;
        private Coroutine _notificationRoutine;
        private readonly StringBuilder _scoreBuilder = new StringBuilder();

        private void Start()
        {
            _match = SceneInterface.Resolve<IMatchStateSource>(_matchSource);
        }

        private void OnEnable()
        {
            GameEvents.OnSystemNotification += HandleNotification;
        }

        private void OnDisable()
        {
            GameEvents.OnSystemNotification -= HandleNotification;
        }

        private void Update()
        {
            if (_match == null) _match = SceneInterface.Resolve<IMatchStateSource>(_matchSource);
            bool online = _match != null && _match.IsOnline;

            if (_textState != null) _textState.gameObject.SetActive(online);
            if (_textScore != null) _textScore.gameObject.SetActive(online);
            if (!online) return;

            if (_textState != null)
            {
                switch (_match.State)
                {
                    case MatchState.WaitingForPlayers: _textState.text = "Waiting for players..."; break;
                    case MatchState.Countdown: _textState.text = "Starting in " + Mathf.CeilToInt(_match.CountdownRemaining); break;
                    default: _textState.text = string.Empty; break; // ระหว่างแมตช์ไม่ต้องแสดงสถานะ
                }
            }

            if (_textScore != null)
            {
                _scoreBuilder.Clear();
                foreach (var kv in _match.RoundWinsByPlayer)
                {
                    _scoreBuilder.Append('P').Append(kv.Key + 1).Append(": ").Append(kv.Value)
                                 .Append(" / ").Append(_match.RoundsToWin).Append("   ");
                }
                _textScore.text = _scoreBuilder.ToString();
            }
        }

        private void HandleNotification(string message)
        {
            if (_textNotification == null) return;
            if (_notificationRoutine != null) StopCoroutine(_notificationRoutine);
            _notificationRoutine = StartCoroutine(ShowNotificationRoutine(message));
        }

        private IEnumerator ShowNotificationRoutine(string message)
        {
            _textNotification.text = message;
            _textNotification.gameObject.SetActive(true);
            yield return new WaitForSeconds(3.0f);
            _textNotification.gameObject.SetActive(false);
        }
    }
}
