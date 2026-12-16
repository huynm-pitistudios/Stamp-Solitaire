using System;
using System.Collections.Generic;

namespace BuuCuc
{
    public sealed class PlayingCard
    {
        public int Id;
        public int Topic;
        public int WordIndex;
        public bool ImageMode;
        public bool FaceUp;
    }

    public struct SlotState
    {
        public int Topic;
        public int Need;
        public int Have;
        public int Character;
    }

    public sealed class MoveResult
    {
        public bool Accepted;
        public bool Silent;
        public string Toast;
        public bool ClearedSlot;
        public int SlotIndex;
        public int FinishedTopic = -1;
        public int FinishedCount;
        public bool Won;
        public bool Lost;
    }

    /// <summary>
    /// Luật chơi đúng bản HTML: xếp chuỗi cùng chủ đề, giao cho nhân vật, rút chồng bài, hoàn tác, gợi ý.
    /// </summary>
    public sealed class BuuCucSession
    {
        const int c_ColumnCount = 5;
        const int c_SlotCount = 3;

        readonly List<PlayingCard> m_Cards = new List<PlayingCard>();
        readonly List<int>[] m_Columns = new List<int>[c_ColumnCount];
        readonly List<int> m_Stock = new List<int>();
        readonly List<int> m_Waste = new List<int>();
        readonly List<int> m_Queue = new List<int>();
        readonly List<Snapshot> m_History = new List<Snapshot>();
        readonly int[] m_DoneSlot = new int[64];

        TopicData[] m_Topics = Array.Empty<TopicData>();
        SlotState[] m_Slots = new SlotState[c_SlotCount];
        int[] m_LevelTopicOrder = Array.Empty<int>();
        int[] m_NeedByTopic = Array.Empty<int>();
        int m_Rng;
        int m_CharacterCursor;
        int m_Undo = 5;

        public int Level { get; private set; }
        public int Moves { get; private set; }
        public int UndoCharges => m_Undo;
        public int HintCharges { get; private set; }
        public int TopicsLeft { get; private set; }
        public int TopicCount { get; private set; }
        public int TotalCards => m_Cards.Count;
        public int ImageTopic { get; private set; } = -1;
        public bool Over { get; private set; }
        public IReadOnlyList<PlayingCard> Cards => m_Cards;
        public IReadOnlyList<int> LevelTopicOrder => m_LevelTopicOrder;
        public TopicData[] Topics => m_Topics;

        public SlotState GetSlot(int index) => m_Slots[index];
        public IReadOnlyList<int> GetColumn(int index) => m_Columns[index];
        public IReadOnlyList<int> Stock => m_Stock;
        public IReadOnlyList<int> Waste => m_Waste;

        public void SetTopics(TopicData[] topics) => m_Topics = topics;

        public void NewGame(int level, int salt)
        {
            Level = Math.Max(1, level);
            m_Rng = Level * 7919 + salt * 131;
            m_Cards.Clear();
            m_Stock.Clear();
            m_Waste.Clear();
            m_Queue.Clear();
            m_History.Clear();
            for (int i = 0; i < m_DoneSlot.Length; i++)
                m_DoneSlot[i] = -1;
            for (int i = 0; i < c_ColumnCount; i++)
                m_Columns[i] = new List<int>();

            int topicCount = Math.Min(8, 2 + Level);
            var ids = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7 };
            Shuffle(ids);
            if (ids.Count > topicCount)
                ids.RemoveRange(topicCount, ids.Count - topicCount);

            ImageTopic = -1;
            if (Level == 1 || NextFloat() < 0.5f)
                ImageTopic = ids[(int)(NextFloat() * ids.Count)];

            m_NeedByTopic = new int[m_Topics.Length];
            foreach (int topic in ids)
            {
                int span = Math.Min(3, Level) + 1;
                int count = 3 + (int)(NextFloat() * span);
                var order = new List<int>();
                for (int w = 0; w < m_Topics[topic].words.Count; w++)
                    order.Add(w);
                Shuffle(order);
                m_NeedByTopic[topic] = count;
                for (int n = 0; n < count; n++)
                {
                    m_Cards.Add(new PlayingCard
                    {
                        Id = m_Cards.Count,
                        Topic = topic,
                        WordIndex = order[n],
                        ImageMode = topic == ImageTopic,
                        FaceUp = false
                    });
                }
            }

            var deck = new List<int>();
            for (int i = 0; i < m_Cards.Count; i++)
                deck.Add(i);
            Shuffle(deck);

            int tableauCount = (int)Math.Floor(m_Cards.Count * 0.7);
            int cursor = 0;
            for (int column = 0; column < c_ColumnCount; column++)
            {
                int height = tableauCount / c_ColumnCount + (column < tableauCount % c_ColumnCount ? 1 : 0);
                for (int row = 0; row < height; row++)
                    m_Columns[column].Add(deck[cursor++]);
                if (m_Columns[column].Count > 0)
                    m_Cards[m_Columns[column][m_Columns[column].Count - 1]].FaceUp = true;
            }

            for (int i = cursor; i < deck.Count; i++)
                m_Stock.Add(deck[i]);

            m_Queue.AddRange(ids);
            for (int i = 0; i < c_SlotCount; i++)
            {
                int topic = DequeueTopic();
                m_Slots[i] = new SlotState
                {
                    Topic = topic,
                    Need = topic < 0 ? 0 : m_NeedByTopic[topic],
                    Have = 0,
                    Character = topic < 0 ? -1 : i
                };
            }

            m_CharacterCursor = c_SlotCount;
            m_LevelTopicOrder = ids.ToArray();
            TopicCount = ids.Count;
            TopicsLeft = ids.Count;
            Moves = (int)Math.Ceiling(m_Cards.Count * 2.4);
            m_Undo = 5;
            HintCharges = 3;
            Over = false;
        }

        public bool IsInStock(int cardId)
        {
            for (int i = 0; i < m_Stock.Count; i++)
            {
                if (m_Stock[i] == cardId)
                    return true;
            }
            return false;
        }

        public bool IsWasteTop(int cardId) => m_Waste.Count > 0 && m_Waste[m_Waste.Count - 1] == cardId;

        public int ColumnOf(int cardId)
        {
            for (int i = 0; i < c_ColumnCount; i++)
            {
                if (m_Columns[i].Contains(cardId))
                    return i;
            }
            return -1;
        }

        public List<int> PickColumnRun(int column)
        {
            var run = new List<int>();
            var pile = m_Columns[column];
            if (pile.Count == 0)
                return run;

            PlayingCard top = m_Cards[pile[pile.Count - 1]];
            if (!top.FaceUp)
                return run;

            int start = pile.Count - 1;
            while (start > 0)
            {
                PlayingCard below = m_Cards[pile[start - 1]];
                if (!below.FaceUp || below.Topic != top.Topic)
                    break;
                start--;
            }

            for (int i = start; i < pile.Count; i++)
                run.Add(pile[i]);
            return run;
        }

        public MoveResult Draw()
        {
            var result = new MoveResult();
            if (Over)
                return result;

            if (m_Stock.Count > 0)
            {
                PushHistory();
                int id = m_Stock[0];
                m_Stock.RemoveAt(0);
                m_Cards[id].FaceUp = true;
                m_Waste.Add(id);
                Moves--;
                result.Accepted = true;
                ApplyEnd(result);
                return result;
            }

            if (m_Waste.Count > 0)
            {
                PushHistory();
                m_Stock.Clear();
                m_Stock.AddRange(m_Waste);
                m_Waste.Clear();
                for (int i = 0; i < m_Stock.Count; i++)
                    m_Cards[m_Stock[i]].FaceUp = false;
                result.Accepted = true;
            }

            return result;
        }

        public MoveResult TryMove(bool fromWaste, int sourceColumn, List<int> run, bool toSlot, int targetIndex)
        {
            var result = new MoveResult();
            if (Over || run == null || run.Count == 0)
                return result;

            string error = Check(run, fromWaste, sourceColumn, toSlot, targetIndex);
            if (error != null)
            {
                result.Silent = error == "x";
                result.Toast = result.Silent ? null : error;
                return result;
            }

            PushHistory();
            if (fromWaste)
                m_Waste.RemoveAt(m_Waste.Count - 1);
            else
            {
                var pile = m_Columns[sourceColumn];
                pile.RemoveRange(pile.Count - run.Count, run.Count);
                if (pile.Count > 0)
                    m_Cards[pile[pile.Count - 1]].FaceUp = true;
            }

            if (toSlot)
                PlaceInSlot(targetIndex, run, result);
            else
                m_Columns[targetIndex].AddRange(run);

            Moves--;
            result.Accepted = true;
            ApplyEnd(result);
            return result;
        }

        public bool Undo()
        {
            if (m_Undo < 1 || m_History.Count == 0)
                return false;

            Snapshot snapshot = m_History[m_History.Count - 1];
            m_History.RemoveAt(m_History.Count - 1);
            for (int i = 0; i < c_ColumnCount; i++)
                m_Columns[i] = new List<int>(snapshot.Columns[i]);
            m_Stock.Clear();
            m_Stock.AddRange(snapshot.Stock);
            m_Waste.Clear();
            m_Waste.AddRange(snapshot.Waste);
            m_Queue.Clear();
            m_Queue.AddRange(snapshot.Queue);
            m_Slots = snapshot.Slots;
            Array.Copy(snapshot.DoneSlot, m_DoneSlot, m_DoneSlot.Length);
            for (int i = 0; i < m_Cards.Count; i++)
                m_Cards[i].FaceUp = snapshot.FaceUp[i];
            TopicsLeft = snapshot.TopicsLeft;
            Moves = snapshot.Moves;
            m_CharacterCursor = snapshot.CharacterCursor;
            m_Undo--;
            Over = false;
            return true;
        }

        public bool TryFindHint(out List<int> run, out bool fromWaste, out int sourceColumn, out bool toSlot, out int targetIndex)
        {
            run = null;
            fromWaste = false;
            sourceColumn = -1;
            toSlot = false;
            targetIndex = -1;

            var sources = new List<(bool waste, int column)>();
            for (int i = 0; i < c_ColumnCount; i++)
                sources.Add((false, i));
            sources.Add((true, -1));

            for (int pass = 0; pass < 2; pass++)
            {
                foreach ((bool waste, int column) in sources)
                {
                    List<int> candidate = waste
                        ? (m_Waste.Count == 0 ? new List<int>() : new List<int> { m_Waste[m_Waste.Count - 1] })
                        : PickColumnRun(column);
                    if (candidate.Count == 0)
                        continue;

                    if (pass == 0)
                    {
                        for (int slot = 0; slot < c_SlotCount; slot++)
                        {
                            if (Check(candidate, waste, column, true, slot) != null)
                                continue;
                            run = candidate;
                            fromWaste = waste;
                            sourceColumn = column;
                            toSlot = true;
                            targetIndex = slot;
                            return true;
                        }
                    }
                    else
                    {
                        for (int dest = 0; dest < c_ColumnCount; dest++)
                        {
                            if (!waste && dest == column)
                                continue;
                            if (Check(candidate, waste, column, false, dest) != null)
                                continue;
                            bool empty = m_Columns[dest].Count == 0;
                            bool partialColumn = !waste && m_Columns[column].Count > candidate.Count;
                            if (empty && !partialColumn)
                                continue;
                            run = candidate;
                            fromWaste = waste;
                            sourceColumn = column;
                            toSlot = false;
                            targetIndex = dest;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public void SpendHint()
        {
            if (HintCharges > 0)
                HintCharges--;
        }

        public void GrantMoves(int amount)
        {
            Moves += amount;
            Over = false;
        }

        public WordData WordOf(PlayingCard card) => m_Topics[card.Topic].words[card.WordIndex];

        string Check(List<int> run, bool fromWaste, int sourceColumn, bool toSlot, int targetIndex)
        {
            PlayingCard lead = m_Cards[run[0]];
            if (!toSlot)
            {
                if (!fromWaste && targetIndex == sourceColumn)
                    return "x";
                var pile = m_Columns[targetIndex];
                if (pile.Count == 0)
                    return null;
                return m_Cards[pile[pile.Count - 1]].Topic == lead.Topic
                    ? null
                    : "Chỉ xếp chồng lá cùng chủ đề";
            }

            SlotState slot = m_Slots[targetIndex];
            return slot.Topic == lead.Topic ? null : "Nhân vật này cần chủ đề khác";
        }

        void PlaceInSlot(int slotIndex, List<int> run, MoveResult result)
        {
            SlotState slot = m_Slots[slotIndex];
            foreach (int id in run)
                m_DoneSlot[id] = slotIndex;
            slot.Have += run.Count;
            if (slot.Have < slot.Need)
            {
                m_Slots[slotIndex] = slot;
                return;
            }

            result.ClearedSlot = true;
            result.SlotIndex = slotIndex;
            result.FinishedTopic = slot.Topic;
            result.FinishedCount = slot.Need;
            TopicsLeft--;

            int next = DequeueTopic();
            if (next < 0)
            {
                slot.Topic = -1;
                slot.Need = 0;
                slot.Have = 0;
                slot.Character = -1;
            }
            else
            {
                slot.Topic = next;
                slot.Need = m_NeedByTopic[next];
                slot.Have = 0;
                slot.Character = m_CharacterCursor % 6;
                m_CharacterCursor++;
            }

            m_Slots[slotIndex] = slot;
        }

        int DequeueTopic()
        {
            if (m_Queue.Count == 0)
                return -1;
            int topic = m_Queue[0];
            m_Queue.RemoveAt(0);
            return topic;
        }

        void ApplyEnd(MoveResult result)
        {
            if (TopicsLeft < 1)
            {
                Over = true;
                result.Won = true;
            }
            else if (Moves < 1)
            {
                Over = true;
                result.Lost = true;
            }
        }

        void PushHistory()
        {
            var snapshot = new Snapshot
            {
                Columns = new int[c_ColumnCount][],
                Stock = m_Stock.ToArray(),
                Waste = m_Waste.ToArray(),
                Queue = m_Queue.ToArray(),
                Slots = (SlotState[])m_Slots.Clone(),
                DoneSlot = (int[])m_DoneSlot.Clone(),
                FaceUp = new bool[m_Cards.Count],
                TopicsLeft = TopicsLeft,
                Moves = Moves,
                CharacterCursor = m_CharacterCursor
            };
            for (int i = 0; i < c_ColumnCount; i++)
                snapshot.Columns[i] = m_Columns[i].ToArray();
            for (int i = 0; i < m_Cards.Count; i++)
                snapshot.FaceUp[i] = m_Cards[i].FaceUp;
            m_History.Add(snapshot);
        }

        void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = (int)(NextFloat() * (i + 1));
                if (j > i)
                    j = i;
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        float NextFloat()
        {
            m_Rng = unchecked(m_Rng + unchecked((int)0x6D2B79F5));
            int mixed = Imul(m_Rng ^ (int)((uint)m_Rng >> 15), m_Rng | 1);
            mixed = unchecked(mixed + Imul(mixed ^ (int)((uint)mixed >> 7), mixed | 61)) ^ mixed;
            uint bits = (uint)(mixed ^ (int)((uint)mixed >> 14));
            return bits / 4294967296f;
        }

        static int Imul(int a, int b) => unchecked(a * b);

        sealed class Snapshot
        {
            public int[][] Columns;
            public int[] Stock;
            public int[] Waste;
            public int[] Queue;
            public SlotState[] Slots;
            public int[] DoneSlot;
            public bool[] FaceUp;
            public int TopicsLeft;
            public int Moves;
            public int CharacterCursor;
        }
    }
}
