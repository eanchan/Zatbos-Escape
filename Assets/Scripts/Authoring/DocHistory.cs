using System.Collections.Generic;

namespace LetterPlatformer.Authoring
{
    /// <summary>
    /// Undo/redo by whole-document snapshots (levels are a few thousand chars, so this is cheap and can't drift).
    /// Call <see cref="Commit"/> after each finished action (a stroke, a paste, a resize).
    /// </summary>
    public sealed class DocHistory
    {
        public const int Limit = 300;

        private readonly List<(LevelDoc doc, string label)> _undo = new List<(LevelDoc, string)>();
        private readonly List<(LevelDoc doc, string label)> _redo = new List<(LevelDoc, string)>();
        private LevelDoc _current;

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;
        public int UndoCount => _undo.Count;

        /// <summary>A copy of the last committed document (to throw away uncommitted changes).</summary>
        public LevelDoc Peek() => _current?.Clone();

        /// <summary>Start fresh from <paramref name="doc"/> (new level opened).</summary>
        public void Reset(LevelDoc doc)
        {
            _undo.Clear();
            _redo.Clear();
            _current = doc.Clone();
        }

        /// <summary>Record that <paramref name="doc"/> now differs from the last commit. No-op if nothing changed.</summary>
        public bool Commit(LevelDoc doc, string label)
        {
            if (_current != null && _current.ContentEquals(doc)) return false;
            if (_current != null)
            {
                _undo.Add((_current, label));
                if (_undo.Count > Limit) _undo.RemoveAt(0);
            }
            _redo.Clear();
            _current = doc.Clone();
            return true;
        }

        /// <summary>The document before the last action, or null. <paramref name="label"/> says what was undone.</summary>
        public LevelDoc Undo(out string label)
        {
            label = null;
            if (_undo.Count == 0) return null;
            var (doc, l) = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Add((_current, l));
            _current = doc;
            label = l;
            return doc.Clone();
        }

        /// <summary>
        /// The whole timeline for a history list: "opened", then each action. <paramref name="current"/> is where you
        /// are (entries after it are redoable).
        /// </summary>
        public List<string> Timeline(out int current)
        {
            var list = new List<string> { "opened" };
            foreach (var u in _undo) list.Add(u.label);
            current = list.Count - 1;
            for (int i = _redo.Count - 1; i >= 0; i--) list.Add(_redo[i].label);
            return list;
        }

        /// <summary>Undo or redo until the timeline is at <paramref name="index"/>. Null if already there.</summary>
        public LevelDoc JumpTo(int index)
        {
            Timeline(out int current);
            if (index == current) return null;
            LevelDoc d = null;
            while (current > index && _undo.Count > 0) { d = Undo(out _); current--; }
            while (current < index && _redo.Count > 0) { d = Redo(out _); current++; }
            return d;
        }

        public LevelDoc Redo(out string label)
        {
            label = null;
            if (_redo.Count == 0) return null;
            var (doc, l) = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            _undo.Add((_current, l));
            _current = doc;
            label = l;
            return doc.Clone();
        }
    }
}
