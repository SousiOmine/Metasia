using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System.Collections;
using System;
using System.Collections.Generic;
using Metasia.Core.Objects;

namespace Metasia.Editor.Models.EditCommands.Commands
{
    public class MoveClipsCommand : IEditCommand
    {
        public string Description => "クリップの移動";

        private readonly IReadOnlyList<ClipMoveInfo> _moveInfos;

        public MoveClipsCommand(IEnumerable<ClipMoveInfo> moveInfos)
        {
            ArgumentNullException.ThrowIfNull(moveInfos);
            _moveInfos = new List<ClipMoveInfo>(moveInfos);
        }

        private int _appliedCount;

        public void Execute()
        {
            _appliedCount = 0;
            for (int i = 0; i < _moveInfos.Count; i++)
            {
                // 要素の途中で失敗してもUndoで戻せるよう、適用を始める前に件数へ含める
                _appliedCount = i + 1;
                var moveInfo = _moveInfos[i];
                if (moveInfo.SourceLayer != moveInfo.TargetLayer)
                {
                    moveInfo.SourceLayer.Objects.Remove(moveInfo.TargetObject);
                }

                moveInfo.TargetObject.StartFrame = moveInfo.NewStartFrame;
                moveInfo.TargetObject.EndFrame = moveInfo.NewEndFrame;

                if (moveInfo.SourceLayer != moveInfo.TargetLayer)
                {
                    moveInfo.TargetLayer.Objects.Add(moveInfo.TargetObject);
                }

            }
        }

        public void Undo()
        {
            for (int i = _appliedCount - 1; i >= 0; i--)
            {
                var moveInfo = _moveInfos[i];
                if (moveInfo.SourceLayer != moveInfo.TargetLayer)
                {
                    moveInfo.TargetLayer.Objects.Remove(moveInfo.TargetObject);
                }

                moveInfo.TargetObject.StartFrame = moveInfo.OldStartFrame;
                moveInfo.TargetObject.EndFrame = moveInfo.OldEndFrame;

                if (moveInfo.SourceLayer != moveInfo.TargetLayer)
                {
                    moveInfo.SourceLayer.Objects.Add(moveInfo.TargetObject);
                }
            }
            _appliedCount = 0;
        }
    }
}
