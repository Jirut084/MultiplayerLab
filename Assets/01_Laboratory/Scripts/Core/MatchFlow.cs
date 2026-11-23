using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DG333.Core
{
    /// <summary>
    /// สิ่งที่ MatchFlow ต้องการจากผู้ใช้งาน (Online: UM_GameStateManager บน Server / Local: LocalGameManager)
    /// MatchFlow ดูแล "กติกา" ส่วนผู้ implement ดูแล "การนำไปใช้" เช่น Sync, Event, วาง Player
    /// </summary>
    public interface IMatchFlowHost
    {
        int PlayerCount { get; }

        void SetState(MatchState state);
        void SetCountdown(float secondsRemaining);

        /// <summary>คืน HP/Stamina และวางผู้เล่นทุกคนที่จุดเกิดของรอบใหม่</summary>
        void ResetPlayersForRound();

        /// <summary>จำนวนผู้เล่นที่ยังมีชีวิต และ playerIndex ของคนสุดท้ายที่รอด (-1 ถ้าไม่มี)</summary>
        int GetAlivePlayers(out int lastAliveIndex);

        void ClearWins();
        void OnRoundWon(int winnerIndex, int totalWins);
        void OnRoundDraw();
        void OnMatchWon(int winnerIndex);
        void Announce(string message);

        /// <summary>ผู้ใช้สั่ง Restart หลังจบแมตช์ (อ่านแล้วต้องล้างค่าเอง)</summary>
        bool ConsumeRestartRequest();
    }

    public enum CoopStatus
    {
        Pending,
        Victory,
        Defeat
    }

    /// <summary>
    /// ส่วนเสริมของ IMatchFlowHost สำหรับโหมด Co-op (เช่น Base Defense): ผู้เล่นทุกคนอยู่ทีมเดียวกัน
    /// ชนะเมื่อรอดครบเวฟ แพ้เมื่อฐานพังหรือผู้เล่นตายหมด — ไม่มีรอบ/คะแนนรายคน (Host ที่ไม่ implement จะเล่น Last-survivor ตามเดิม)
    /// </summary>
    public interface ICoopMatchHost
    {
        bool CoopEnabled { get; }
        CoopStatus EvaluateCoop(int playersAtStart);
        void OnCoopResult(bool victory);
    }

    /// <summary>กติกาตัดสินรอบ (Last-survivor) ใช้ร่วมกันทุกโหมด</summary>
    public static class RoundRules
    {
        public const int Pending = -2;
        public const int Draw = -1;

        /// <summary>
        /// คืน Pending = รอบยังไม่จบ, Draw = ไม่มีผู้รอด, >=0 = playerIndex ผู้ชนะ
        /// ถ้าเริ่มรอบด้วยผู้เล่นน้อยกว่า 2 คน (โหมดทดสอบ) รอบจะไม่จบเอง
        /// </summary>
        public static int Evaluate(int playersAtStart, int aliveCount, int lastAliveIndex)
        {
            if (playersAtStart < 2) return Pending;
            if (aliveCount >= 2) return Pending;
            return aliveCount == 1 ? lastAliveIndex : Draw;
        }
    }

    /// <summary>
    /// วงจรแมตช์แบบ lab_01: รอผู้เล่น → (นับถอยหลัง → สู้ → จบรอบ) ซ้ำจนมีผู้ชนะ roundsToWin รอบ → รอ Restart
    /// เป็น IEnumerator ล้วน ๆ (ไม่พึ่ง Mirror) — ผู้เรียกใช้ StartCoroutine(MatchFlow.Run(...)) บน MonoBehaviour ของตน
    /// </summary>
    public static class MatchFlow
    {
        public struct Settings
        {
            public int MinPlayersToStart;
            public float CountdownDuration;
            public int RoundsToWin;
            public float RoundResetDelay;
            public float MatchSummaryDelay;
        }

        public static IEnumerator Run(IMatchFlowHost host, Settings settings)
        {
            var wins = new Dictionary<int, int>();

            while (true)
            {
                // 1. รอผู้เล่นครบ
                host.SetState(MatchState.WaitingForPlayers);
                host.ClearWins();
                wins.Clear();
                while (host.PlayerCount < settings.MinPlayersToStart)
                {
                    yield return new WaitForSeconds(0.5f);
                }

                // 2. เล่นเป็นรอบ ๆ จนมีผู้ชนะแมตช์
                int matchWinner = -1;
                while (matchWinner < 0)
                {
                    host.ResetPlayersForRound();

                    host.SetState(MatchState.Countdown);
                    float remaining = settings.CountdownDuration;
                    host.SetCountdown(remaining);
                    while (remaining > 0f)
                    {
                        yield return new WaitForSeconds(1.0f);
                        remaining -= 1.0f;
                        host.SetCountdown(Mathf.Max(0f, remaining));
                    }

                    host.SetState(MatchState.InMatch);
                    host.Announce("FIGHT!");

                    int playersAtStart = host.PlayerCount;

                    // โหมด Co-op: จบทั้งแมตช์ด้วยผลชนะ/แพ้ของทีม (ไม่มีรอบ/ผู้ชนะรายคน)
                    if (host is ICoopMatchHost coop && coop.CoopEnabled)
                    {
                        CoopStatus status = CoopStatus.Pending;
                        while (status == CoopStatus.Pending)
                        {
                            yield return new WaitForSeconds(0.1f);
                            status = coop.EvaluateCoop(playersAtStart);
                        }

                        host.SetState(MatchState.RoundOver);
                        coop.OnCoopResult(status == CoopStatus.Victory);
                        yield return new WaitForSeconds(settings.MatchSummaryDelay);
                        host.SetState(MatchState.MatchSummary);
                        matchWinner = 0; // ออกจากลูปรอบ → รอ Restart
                        break;
                    }

                    int roundWinner = RoundRules.Pending;
                    while (roundWinner == RoundRules.Pending)
                    {
                        yield return new WaitForSeconds(0.1f);
                        int alive = host.GetAlivePlayers(out int lastAlive);
                        roundWinner = RoundRules.Evaluate(playersAtStart, alive, lastAlive);
                    }

                    host.SetState(MatchState.RoundOver);

                    if (roundWinner >= 0)
                    {
                        int total = (wins.TryGetValue(roundWinner, out int w) ? w : 0) + 1;
                        wins[roundWinner] = total;
                        host.OnRoundWon(roundWinner, total);

                        if (total >= settings.RoundsToWin) matchWinner = roundWinner;
                    }
                    else
                    {
                        host.OnRoundDraw();
                    }

                    if (matchWinner >= 0)
                    {
                        yield return new WaitForSeconds(settings.MatchSummaryDelay);
                        host.SetState(MatchState.MatchSummary);
                        host.OnMatchWon(matchWinner);
                    }
                    else
                    {
                        yield return new WaitForSeconds(settings.RoundResetDelay);
                    }
                }

                // 3. รอสั่ง Restart
                while (!host.ConsumeRestartRequest())
                {
                    yield return null;
                }
            }
        }
    }
}
