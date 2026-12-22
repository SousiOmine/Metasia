using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Core.Objects;
using Metasia.Core.Objects.Clips;
using System;

namespace Metasia.Editor.Models.EditCommands.Commands
{
    public class AddClipCommand : IEditCommand
    {
        public string Description => "クリップの追加";

        private readonly ClipObject _targetObject;
        private readonly LayerObject _ownerLayer;
        private bool _added;

        public AddClipCommand(LayerObject ownerLayer, ClipObject targetObject)
        {
            _ownerLayer = ownerLayer ?? throw new ArgumentNullException(nameof(ownerLayer));
            _targetObject = targetObject ?? throw new ArgumentNullException(nameof(targetObject));
        }

        public void Execute()
        {
            if (string.IsNullOrWhiteSpace(_targetObject.Id))
            {
                _targetObject.Id = Guid.NewGuid().ToString();
            }

            // オブジェクトをレイヤーに追加
            if (!_ownerLayer.Objects.Contains(_targetObject))
            {
                _ownerLayer.Objects.Add(_targetObject);
                _added = true;
            }
            else
            {
                _added = false;
            }
        }

        public void Undo()
        {
            // このコマンドで追加したときだけレイヤーから削除する
            if (_added && _ownerLayer.Objects.Contains(_targetObject))
            {
                _ownerLayer.Objects.Remove(_targetObject);
            }
            _added = false;
        }
    }
}
