#if !COMPILER_UDONSHARP && UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Text;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using VRC.Udon;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Emychess.EditorTools
{
    /// <summary>
    /// Measures how long the scripts of a chess table take. Start it in Play mode with the menu EmyChess > Benchmark.
    /// It plays on a free table the way a desktop player would and compares the times with the last run.
    /// </summary>
    /// <remarks>
    /// The events are sent to the UdonBehaviours, so this times the compiled Udon programs and not the C# scripts.
    /// </remarks>
    public static class Benchmark
    {
        private const string MenuPath = "EmyChess/Benchmark";
        private const string SavedTimePrefix = "EmyChess.Benchmark.";
        private const int FrameRuns = 200;
        private const int EventRuns = 20;
        private const int ImportRuns = 3;

        // White can take on d7 next, with the rook from d1. Morphy - Duke of Brunswick and Count Isouard, Paris 1858
        private const string SampleGame = "1. e4 e5 2. Nf3 d6 3. d4 Bg4 4. dxe5 Bxf3 5. Qxf3 dxe5 6. Bc4 Nf6 7. Qb3 Qe7 " +
                                          "8. Nc3 c6 9. Bg5 b5 10. Nxb5 cxb5 11. Bxb5+ Nbd7 12. O-O-O Rd8 *";
        private const int SampleGameLength = 24;
        private const int D1 = 3 * 8;
        private const int D7 = 3 * 8 + 6;

        private static ChessManager manager;
        private static UdonBehaviour table;
        private static StringBuilder report;

        [MenuItem(MenuPath, true)]
        private static bool CanRun()
        {
            return EditorApplication.isPlaying;
        }

        [MenuItem(MenuPath)]
        private static void Run()
        {
            manager = Object.FindObjectOfType<ChessManager>();
            if (manager == null)
            {
                Debug.LogError("[EmyChess] The benchmark needs a chess table in the scene.");
                return;
            }
            table = UdonSharpEditorUtility.GetBackingUdonBehaviour(manager);
            if ((bool)table.GetProgramVariable(nameof(ChessManager.inProgress)))
            {
                Debug.LogError("[EmyChess] The benchmark needs a free table. Hold Reset first.", manager);
                return;
            }

            report = new StringBuilder("[EmyChess] Benchmark, milliseconds: average, slowest, average of the last run\n");
            Measure("One frame, free table", FrameRuns, null, RunFrame);
            Measure("Import " + SampleGameLength + " half moves", ImportRuns, ResetTable, ImportSampleGame);
            Capture();
            if ((int)table.GetProgramVariable(nameof(ChessManager.replayPlyCount)) != SampleGameLength + 1)
            {
                Debug.LogError("[EmyChess] The benchmark stopped: the table refused the sample game or the capture after it.", manager);
                return;
            }
            Send(nameof(ChessManager._UndoLastMove));

            Measure("One frame, game on the board", FrameRuns, null, RunFrame);
            Measure("Refresh the interface", EventRuns, null, () => Send(nameof(ChessManager._RefreshUI)));
            Measure("Select a rook", EventRuns, null, () => ClickPiece(D1));
            Measure("Capture with it", EventRuns, () => ClickPiece(D1), () => ClickPiece(D7), () => Send(nameof(ChessManager._UndoLastMove)));
            Measure("Undo the capture", EventRuns, Capture, () => Send(nameof(ChessManager._UndoLastMove)));
            Measure("One step back in the replay", EventRuns, null, () => Send(nameof(ChessManager._ReplayPrevious)));
            Measure("Export the game", EventRuns, null, () => Send(nameof(ChessManager._ExportPGNToUI)));
            ResetTable();
            Debug.Log(report.ToString(), manager);
        }

        /// <summary>Times an action, without what has to happen before and after it.</summary>
        private static void Measure(string name, int runs, Action before, Action action, Action after = null)
        {
            double total = 0;
            double slowest = 0;
            for (int i = 0; i < runs; i++)
            {
                before?.Invoke();
                Stopwatch watch = Stopwatch.StartNew();
                action();
                double time = watch.Elapsed.TotalMilliseconds;
                after?.Invoke();
                total += time;
                slowest = Math.Max(slowest, time);
            }

            float average = (float)(total / runs);
            string key = SavedTimePrefix + name;
            string last = EditorPrefs.HasKey(key) ? EditorPrefs.GetFloat(key).ToString("0.000") : "-";
            EditorPrefs.SetFloat(key, average);
            report.AppendLine(name + ": " + average.ToString("0.000") + ", " + slowest.ToString("0.000") + ", " + last);
        }

        private static void Send(string eventName)
        {
            table.SendCustomEvent(eventName);
        }

        /// <summary>What the table does in every frame.</summary>
        private static void RunFrame()
        {
            foreach (UdonBehaviour behaviour in manager.transform.parent.GetComponentsInChildren<UdonBehaviour>())
            {
                behaviour.SendCustomEvent("_update");
                behaviour.SendCustomEvent("_postLateUpdate");
            }
        }

        private static void ResetTable()
        {
            Send(nameof(ChessManager._ResetTable));
        }

        private static void ImportSampleGame()
        {
            manager.pgnInputField.text = SampleGame;
            Send(nameof(ChessManager._ImportPGNFromUI));
        }

        private static void Capture()
        {
            ClickPiece(D1);
            ClickPiece(D7);
        }

        private static void ClickPiece(int square)
        {
            UdonBehaviour board = UdonSharpEditorUtility.GetBackingUdonBehaviour(manager.board);
            Component[] grid = (Component[])board.GetProgramVariable(nameof(Board.grid));
            ((UdonBehaviour)grid[square]).SendCustomEvent("_interact");
        }
    }
}
#endif
