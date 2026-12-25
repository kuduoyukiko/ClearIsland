using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Web.Script.Serialization;

public class DeviceSelection {
    public Dictionary<string,string> Hidden = new Dictionary<string,string>();
    public List<string> Manual = new List<string>();
    static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PeripheralRing","devices.json");
    public static DeviceSelection Load() {
        try {
            var value = new JavaScriptSerializer().Deserialize<DeviceSelection>(File.ReadAllText(FileName));
            if(value != null && value.Hidden != null && value.Manual != null) return value;
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(ArgumentException) {} catch(InvalidOperationException) {}
        return new DeviceSelection();
    }
    public void Save() {
        Directory.CreateDirectory(Path.GetDirectoryName(FileName));
        string temp = FileName + ".tmp";
        File.WriteAllText(temp,new JavaScriptSerializer().Serialize(this));
        if(File.Exists(FileName)) File.Replace(temp,FileName,null); else File.Move(temp,FileName);
    }
    static string Key(Device d) {
        if(!String.IsNullOrEmpty(d.ContainerId)) return "container:" + d.ContainerId;
        if(!String.IsNullOrEmpty(d.SourceKey)) return "source:" + d.SourceKey;
        return "device:" + d.HardwareId + "|" + d.Name;
    }
    public List<Device> Apply(List<Device> rows) {
        var visible = rows.Where(d => !Hidden.ContainsKey(Key(d))).ToList();
        foreach(string name in Manual)
            if(!rows.Any(d => String.Equals(d.Name,name,StringComparison.OrdinalIgnoreCase)))
                visible.Add(new Device { Name=name, Link="手动添加", Level=-1 });
        return visible.OrderBy(d=>d.Level<0?101:d.Level).ThenBy(d=>d.Name).ToList();
    }
    class Entry {
        public string Id, Name;
        public override string ToString() { return Name + (Id==null ? "（手动）" : ""); }
    }
    public DeviceSelection Edit(Form owner,List<Device> rows) {
        using(var dialog=new Form { Text="管理设备", ClientSize=new Size(400,346), StartPosition=FormStartPosition.CenterScreen,
                FormBorderStyle=FormBorderStyle.FixedDialog, MinimizeBox=false, MaximizeBox=false }) {
            var list=new CheckedListBox { CheckOnClick=true };
            list.SetBounds(14,42,372,192);
            var caption=new Label { Text="勾选要监控的设备，取消勾选即可移除。",AutoSize=true,Location=new Point(14,16) };
            var names=new Dictionary<string,string>(Hidden);
            foreach(var device in rows) names[Key(device)]=device.Name;
            foreach(var item in names) list.Items.Add(new Entry { Id=item.Key,Name=item.Value },!Hidden.ContainsKey(item.Key));
            foreach(string name in Manual) list.Items.Add(new Entry {Name=name},true);
            var input=new TextBox { MaxLength=80 }; input.SetBounds(14,247,247,26);
            var add=new Button { Text="添加设备名称" }; add.SetBounds(269,244,117,30);
            add.Click+=delegate {
                string name=input.Text.Trim();
                if(name.Length==0) { input.Focus(); return; }
                int index=list.Items.Cast<Entry>().ToList().FindIndex(e=>String.Equals(e.Name,name,StringComparison.OrdinalIgnoreCase));
                if(index<0) index=list.Items.Add(new Entry { Name=name },true);
                else list.SetItemChecked(index,true);
                list.SelectedIndex=index; input.Clear();
            };
            var ok=new Button {Text="保存",DialogResult=DialogResult.OK}; ok.SetBounds(220,300,78,30);
            var cancel=new Button {Text="取消",DialogResult=DialogResult.Cancel}; cancel.SetBounds(308,300,78,30);
            dialog.Controls.AddRange(new Control[]{caption,list,input,add,ok,cancel});
            dialog.CancelButton=cancel;
            if(dialog.ShowDialog(owner)!=DialogResult.OK) return null;
            var result=new DeviceSelection();
            for(int i=0;i<list.Items.Count;i++) {
                Entry item=(Entry)list.Items[i];
                if(item.Id==null && list.GetItemChecked(i)) result.Manual.Add(item.Name);
                if(item.Id!=null && !list.GetItemChecked(i)) result.Hidden[item.Id]=item.Name;
            }
            return result;
        }
    }
}
