using CrashEdit.Crash;

namespace CrashEdit.CE
{
    [OrphanLegacyController(typeof(AnimationEntry))]
    public sealed class AnimationEntryController : EntryController
    {
        public AnimationEntryController(
            AnimationEntry animationentry,
            SubcontrollerGroup parentGroup
        ) : base(animationentry, parentGroup)
        {
            AnimationEntry = animationentry;
            AddMenu(
                "Clone Animation Sequence",
                Menu_Clone_Animation
            );
        }
        public override bool EditorAvailable => true;
        public override Control CreateEditor()
        {
            return new AnimationEntryViewer(GetNSF(), Entry.EID);
        }
        public AnimationEntry AnimationEntry { get; }
		private void Menu_Clone_Animation()
		{
			using var dialog = new FolderBrowserDialog();
			dialog.Description =
				$"Clone Animation: {Entry.EName}";
			dialog.ShowNewFolderButton = true;
			if (dialog.ShowDialog() != DialogResult.OK)
				return;
			try
			{
				AnimationCloner.Export(
					GetNSF(),
					AnimationEntry,
					dialog.SelectedPath
				);
				MessageBox.Show(
					$"Animation: {Entry.EName}\n" +
					$"Frames: {AnimationEntry.Frames.Count}\n" +
					$"Destination: {dialog.SelectedPath}",
					"Animation Cloner - Export completed"
				);
			}
			catch (Exception ex)
			{
				MessageBox.Show(
					ex.ToString(),
					"Animation Cloner - Error",
					MessageBoxButtons.OK,
					MessageBoxIcon.Error
				);
			}
		}
    }
}