// Global using directives to resolve WPF vs WinForms ambiguities
// (UseWindowsForms=true brings in System.Windows.Forms which conflicts with WPF types)

global using Application = System.Windows.Application;
global using UserControl = System.Windows.Controls.UserControl;
global using DragEventArgs = System.Windows.DragEventArgs;
global using DataFormats = System.Windows.DataFormats;
global using DragDropEffects = System.Windows.DragDropEffects;
global using MessageBox = System.Windows.MessageBox;
global using Clipboard = System.Windows.Clipboard;
global using Binding = System.Windows.Data.Binding;
global using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
global using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
