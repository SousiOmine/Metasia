using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using NUnit.Framework;
using Moq;

namespace Metasia.Editor.Tests.Models.EditCommands
{
    [TestFixture]
    public class EditCommandManagerTests
    {
        private EditCommandManager _manager;
        private Mock<IEditCommand> _mockCommand;
        private ProjectState _projectState;

        [SetUp]
        public void Setup()
        {
            _projectState = new ProjectState();
            _manager = new EditCommandManager(_projectState);
            _mockCommand = new Mock<IEditCommand>();
            _mockCommand.Setup(c => c.Description).Returns("Test Command");
        }

        [TearDown]
        public void TearDown()
        {
            _projectState.Dispose();
        }

        [Test]
        public void InitialState_CannotUndoOrRedo()
        {
            // Assert
            Assert.That(_manager.CanUndo, Is.False);
            Assert.That(_manager.CanRedo, Is.False);
        }

        [Test]
        public void Execute_CallsCommandExecute()
        {
            // Act
            _manager.Execute(_mockCommand.Object);

            // Assert
            _mockCommand.Verify(c => c.Execute(), Times.Once);
        }

        [Test]
        public void Execute_EnablesUndo()
        {
            // Act
            _manager.Execute(_mockCommand.Object);

            // Assert
            Assert.That(_manager.CanUndo, Is.True);
            Assert.That(_manager.CanRedo, Is.False);
        }

        [Test]
        public void Execute_ClearsRedoStack()
        {
            // Arrange
            var secondCommand = new Mock<IEditCommand>();
            _manager.Execute(_mockCommand.Object);
            _manager.Undo();
            Assert.That(_manager.CanRedo, Is.True);

            // Act
            _manager.Execute(secondCommand.Object);

            // Assert
            Assert.That(_manager.CanRedo, Is.False);
        }

        [Test]
        public void Execute_FiresCommandExecutedEvent()
        {
            // Arrange
            IEditCommand? executedCommand = null;
            _manager.CommandExecuted += (sender, command) => executedCommand = command;

            // Act
            _manager.Execute(_mockCommand.Object);

            // Assert
            Assert.That(executedCommand, Is.EqualTo(_mockCommand.Object));
        }

        [Test]
        public void Undo_CallsCommandUndo()
        {
            // Arrange
            _manager.Execute(_mockCommand.Object);

            // Act
            _manager.Undo();

            // Assert
            _mockCommand.Verify(c => c.Undo(), Times.Once);
        }

        [Test]
        public void Undo_MovesCommandToRedoStack()
        {
            // Arrange
            _manager.Execute(_mockCommand.Object);

            // Act
            _manager.Undo();

            // Assert
            Assert.That(_manager.CanUndo, Is.False);
            Assert.That(_manager.CanRedo, Is.True);
        }

        [Test]
        public void Undo_FiresCommandUndoneEvent()
        {
            // Arrange
            _manager.Execute(_mockCommand.Object);
            IEditCommand? undoneCommand = null;
            _manager.CommandUndone += (sender, command) => undoneCommand = command;

            // Act
            _manager.Undo();

            // Assert
            Assert.That(undoneCommand, Is.EqualTo(_mockCommand.Object));
        }

        [Test]
        public void Undo_WhenNoCommands_DoesNothing()
        {
            // Arrange
            bool eventFired = false;
            _manager.CommandUndone += (sender, command) => eventFired = true;

            // Act
            _manager.Undo();

            // Assert
            Assert.That(eventFired, Is.False);
        }

        [Test]
        public void Redo_CallsCommandExecute()
        {
            // Arrange
            _manager.Execute(_mockCommand.Object);
            _manager.Undo();

            // Act
            _manager.Redo();

            // Assert
            _mockCommand.Verify(c => c.Execute(), Times.Exactly(2)); // 初回Execute + Redo
        }

        [Test]
        public void Redo_MovesCommandBackToUndoStack()
        {
            // Arrange
            _manager.Execute(_mockCommand.Object);
            _manager.Undo();

            // Act
            _manager.Redo();

            // Assert
            Assert.That(_manager.CanUndo, Is.True);
            Assert.That(_manager.CanRedo, Is.False);
        }

        [Test]
        public void Redo_FiresCommandRedoneEvent()
        {
            // Arrange
            _manager.Execute(_mockCommand.Object);
            _manager.Undo();
            IEditCommand? redoneCommand = null;
            _manager.CommandRedone += (sender, command) => redoneCommand = command;

            // Act
            _manager.Redo();

            // Assert
            Assert.That(redoneCommand, Is.EqualTo(_mockCommand.Object));
        }

        [Test]
        public void Redo_WhenNoCommands_DoesNothing()
        {
            // Arrange
            bool eventFired = false;
            _manager.CommandRedone += (sender, command) => eventFired = true;

            // Act
            _manager.Redo();

            // Assert
            Assert.That(eventFired, Is.False);
        }

        [Test]
        public void Clear_RemovesAllCommands()
        {
            // Arrange
            _manager.Execute(_mockCommand.Object);
            _manager.Execute(new Mock<IEditCommand>().Object);
            _manager.Undo();
            Assert.That(_manager.CanUndo, Is.True);
            Assert.That(_manager.CanRedo, Is.True);

            // Act
            _manager.Clear();

            // Assert
            Assert.That(_manager.CanUndo, Is.False);
            Assert.That(_manager.CanRedo, Is.False);
        }

        [Test]
        public void ComplexScenario_MultipleCommandsUndoRedo()
        {
            // Arrange
            var command1 = new Mock<IEditCommand>();
            var command2 = new Mock<IEditCommand>();
            var command3 = new Mock<IEditCommand>();

            // Act & Assert - Execute 3 commands
            _manager.Execute(command1.Object);
            _manager.Execute(command2.Object);
            _manager.Execute(command3.Object);
            Assert.That(_manager.CanUndo, Is.True);
            Assert.That(_manager.CanRedo, Is.False);

            // Undo 2 commands
            _manager.Undo();
            _manager.Undo();
            Assert.That(_manager.CanUndo, Is.True);
            Assert.That(_manager.CanRedo, Is.True);

            // Redo 1 command
            _manager.Redo();
            Assert.That(_manager.CanUndo, Is.True);
            Assert.That(_manager.CanRedo, Is.True);

            // Execute new command (should clear redo stack)
            var command4 = new Mock<IEditCommand>();
            _manager.Execute(command4.Object);
            Assert.That(_manager.CanUndo, Is.True);
            Assert.That(_manager.CanRedo, Is.False);
        }

        [Test]
        public void IsDirty_InitiallyFalse()
        {
            Assert.That(_projectState.IsDirty, Is.False);
        }

        [Test]
        public void IsDirty_TrueAfterExecute()
        {
            _manager.Execute(_mockCommand.Object);
            Assert.That(_projectState.IsDirty, Is.True);
        }

        [Test]
        public void IsDirty_TrueAfterUndo()
        {
            _manager.Execute(_mockCommand.Object);
            _projectState.IsDirty = false;
            _manager.Undo();
            Assert.That(_projectState.IsDirty, Is.True);
        }

        [Test]
        public void IsDirty_TrueAfterRedo()
        {
            _manager.Execute(_mockCommand.Object);
            _manager.Undo();
            _projectState.IsDirty = false;
            _manager.Redo();
            Assert.That(_projectState.IsDirty, Is.True);
        }

        [Test]
        public void IsDirty_FalseAfterClear()
        {
            _manager.Execute(_mockCommand.Object);
            _manager.Clear();
            Assert.That(_projectState.IsDirty, Is.False);
        }

        [Test]
        public void Undo_WhenCommandThrows_LeavesHistoryAndStateUnchanged()
        {
            _manager.Execute(_mockCommand.Object);
            _mockCommand.Setup(c => c.Undo()).Throws(new InvalidOperationException("失敗"));
            bool undoneFired = false;
            _manager.CommandUndone += (_, _) => undoneFired = true;
            _projectState.IsDirty = false;

            Assert.Throws<InvalidOperationException>(() => _manager.Undo());

            Assert.That(_manager.CanUndo, Is.True);
            Assert.That(_manager.CanRedo, Is.False);
            Assert.That(undoneFired, Is.False);
            Assert.That(_projectState.IsDirty, Is.False);

            _mockCommand.Setup(c => c.Undo());
            _manager.Undo();
            Assert.That(_manager.CanUndo, Is.False);
            Assert.That(_manager.CanRedo, Is.True);
        }

        [Test]
        public void Redo_WhenCommandThrows_LeavesHistoryUnchanged()
        {
            _manager.Execute(_mockCommand.Object);
            _manager.Undo();
            _mockCommand.Setup(c => c.Execute()).Throws(new InvalidOperationException("失敗"));
            bool redoneFired = false;
            _manager.CommandRedone += (_, _) => redoneFired = true;

            Assert.Throws<InvalidOperationException>(() => _manager.Redo());

            Assert.That(_manager.CanUndo, Is.False);
            Assert.That(_manager.CanRedo, Is.True);
            Assert.That(redoneFired, Is.False);

            _mockCommand.Setup(c => c.Execute());
            _manager.Redo();
            Assert.That(_manager.CanUndo, Is.True);
            Assert.That(_manager.CanRedo, Is.False);
        }

        [Test]
        public void Execute_WhenPreviewCancelThrows_LeavesHistoryUnchanged()
        {
            var previewCommand = new Mock<IEditCommand>();
            previewCommand.Setup(c => c.Undo()).Throws(new InvalidOperationException("失敗"));
            _manager.PreviewExecute(previewCommand.Object);

            Assert.Throws<InvalidOperationException>(() => _manager.Execute(_mockCommand.Object));

            Assert.That(_manager.CanUndo, Is.False);
            Assert.That(_manager.CanRedo, Is.False);
            _mockCommand.Verify(c => c.Execute(), Times.Never);
        }

        [Test]
        public void IsDirtyChanged_FiredWhenIsDirtyChanges()
        {
            var fired = false;
            _projectState.IsDirtyChanged += () => fired = true;

            _manager.Execute(_mockCommand.Object);
            Assert.That(fired, Is.True);
        }
    }
}
