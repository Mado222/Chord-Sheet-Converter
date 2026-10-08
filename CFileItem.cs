namespace ChordSheetConverter
{
    public class CFileItem : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        private string _FileNamePath = "";
        public string fileNamePath
        {
            get { return _FileNamePath; }
            set { _FileNamePath = value; PropertyChanged?.Invoke(this, new(nameof(fileNamePath))); }
        }

        private string _ProcessStatus= "";
        public string processStatus
        {
            get { return _ProcessStatus; }
            set { _ProcessStatus = value; PropertyChanged?.Invoke(this, new(nameof(processStatus))); }
        }

        public CFileItem()
        { }

        public CFileItem(string fileNamePath, string processStatus)
        {
            this.fileNamePath = fileNamePath;
            this.processStatus = processStatus;
        }
    }
}
