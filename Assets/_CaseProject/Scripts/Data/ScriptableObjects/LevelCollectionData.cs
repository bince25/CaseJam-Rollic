using System.Collections.Generic;
using UnityEngine;

namespace CaseJam.Data
{
    [CreateAssetMenu(fileName = "LevelCollection", menuName = "Case Jam/Level Collection")]
    public class LevelCollectionData : ScriptableObject
    {
        [SerializeField] private List<LevelData> levels = new List<LevelData>();

        public List<LevelData> Levels => levels;

        public bool Contains(LevelData level)
        {
            return level != null && levels.Contains(level);
        }

        public void AddIfMissing(LevelData level)
        {
            if (level == null || levels.Contains(level))
            {
                return;
            }

            levels.Add(level);
        }

        public void SortByLevelIndex()
        {
            levels.Sort((a, b) =>
            {
                if (a == b)
                {
                    return 0;
                }

                if (a == null)
                {
                    return 1;
                }

                if (b == null)
                {
                    return -1;
                }

                return a.LevelIndex.CompareTo(b.LevelIndex);
            });

            levels.RemoveAll(level => level == null);
        }

        public bool MoveLevel(LevelData level, int direction)
        {
            if (level == null || direction == 0)
            {
                return false;
            }

            int index = levels.IndexOf(level);
            if (index < 0)
            {
                return false;
            }

            int targetIndex = Mathf.Clamp(index + direction, 0, levels.Count - 1);
            if (targetIndex == index)
            {
                return false;
            }

            levels.RemoveAt(index);
            levels.Insert(targetIndex, level);
            return true;
        }

        public void NormalizeLevelIndices()
        {
            levels.RemoveAll(level => level == null);

            for (int i = 0; i < levels.Count; i++)
            {
                levels[i].LevelIndex = i + 1;
            }
        }
    }
}
