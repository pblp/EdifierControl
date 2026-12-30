using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Management;
using System.Text;

namespace EdifierControl
{
    internal sealed class BluetoothAdapterInfo
    {
        public string Name;
        public string Status;
        public string DeviceId;
        public string Manufacturer;
        public int ErrorCode;
        public string DriverVersion;
    }

    internal static class BluetoothHealth
    {
        public static string Describe()
        {
            var sb = new StringBuilder();
            try
            {
                List<BluetoothAdapterInfo> adapters = ListAdapters();
                if (adapters.Count == 0)
                {
                    sb.AppendLine(Loc.T("BtNone"));
                    return sb.ToString().Trim();
                }

                bool updateNeeded = false;
                foreach (BluetoothAdapterInfo adapter in adapters)
                {
                    string error = adapter.ErrorCode != 0 ? Loc.F("BtErrorCode", adapter.ErrorCode) : "";
                    sb.AppendLine(Loc.F("BtDevice", adapter.Name, adapter.Status, error));
                    if (string.IsNullOrEmpty(adapter.DriverVersion))
                    {
                        sb.AppendLine(Loc.T("DriverMissing"));
                        updateNeeded = true;
                    }
                    else
                    {
                        sb.AppendLine(Loc.F("DriverVersion", adapter.DriverVersion));
                    }
                    if (NeedsDriverUpdate(adapter))
                        updateNeeded = true;
                    if (!string.IsNullOrEmpty(adapter.DeviceId))
                        sb.AppendLine(PowerHint(adapter.DeviceId));
                }
                sb.AppendLine(updateNeeded ? Loc.T("DriverUpdateNeeded") : Loc.T("DriverUpdateNotNeeded"));
            }
            catch (Exception ex)
            {
                sb.AppendLine(Loc.F("BtReadFail", ex.Message));
            }
            return sb.ToString().Trim();
        }

        public static bool UpdateRecommended()
        {
            try
            {
                foreach (BluetoothAdapterInfo adapter in ListAdapters())
                {
                    if (NeedsDriverUpdate(adapter)) return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static string DriverPageUrl()
        {
            try
            {
                foreach (BluetoothAdapterInfo adapter in ListAdapters())
                {
                    string url = VendorUrl(adapter);
                    if (!string.IsNullOrEmpty(url)) return url;
                }
            }
            catch
            {
            }
            return "ms-settings:windowsupdate";
        }

        public static string DisablePowerSaving()
        {
            try
            {
                List<BluetoothAdapterInfo> adapters = ListAdapters();
                if (adapters.Count == 0)
                    return Loc.T("PowerSaveNoAdapter");

                foreach (BluetoothAdapterInfo adapter in adapters)
                {
                    if (string.IsNullOrEmpty(adapter.DeviceId)) continue;
                    string keyPath = @"SYSTEM\CurrentControlSet\Enum\" + adapter.DeviceId + @"\Device Parameters";
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(keyPath, true))
                    {
                        if (key == null) return Loc.T("PowerSaveOpenFail");
                        key.SetValue("AllowIdleIrpInD3", 0, RegistryValueKind.DWord);
                        key.SetValue("DeviceSelectiveSuspended", 0, RegistryValueKind.DWord);
                    }
                    return Loc.T("PowerSaveDone");
                }
            }
            catch (UnauthorizedAccessException)
            {
                return Loc.T("PowerSaveAdmin");
            }
            catch (Exception ex)
            {
                return Loc.F("PowerSaveFail", ex.Message);
            }
            return Loc.T("PowerSaveNoAdapter");
        }

        static List<BluetoothAdapterInfo> ListAdapters()
        {
            var result = new List<BluetoothAdapterInfo>();
            using (var searcher = new ManagementObjectSearcher("SELECT Name, Status, DeviceID, Manufacturer, ConfigManagerErrorCode, PNPClass FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth' OR Name LIKE '%Bluetooth%'"))
            {
                foreach (ManagementObject obj in searcher.Get())
                {
                    string name = Convert.ToString(obj["Name"]);
                    string id = Convert.ToString(obj["DeviceID"]);
                    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(id)) continue;
                    if (!IsRadioAdapter(name, id)) continue;
                    object errObj = obj["ConfigManagerErrorCode"];
                    result.Add(new BluetoothAdapterInfo
                    {
                        Name = name,
                        Status = Convert.ToString(obj["Status"]),
                        DeviceId = id,
                        Manufacturer = Convert.ToString(obj["Manufacturer"]),
                        ErrorCode = errObj == null ? 0 : Convert.ToInt32(errObj),
                        DriverVersion = ReadDriverVersion(id)
                    });
                }
            }
            return result;
        }

        static bool IsRadioAdapter(string name, string deviceId)
        {
            if (deviceId.StartsWith("BTHENUM\\", StringComparison.OrdinalIgnoreCase) ||
                deviceId.StartsWith("BTH\\", StringComparison.OrdinalIgnoreCase) ||
                deviceId.StartsWith("BTHLE\\", StringComparison.OrdinalIgnoreCase))
                return false;
            if (name.IndexOf("Enumerator", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (name.IndexOf("Radio", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("Adapter", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("RZ616", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("MediaTek", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0 &&
                name.IndexOf("Bluetooth", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("Realtek", StringComparison.OrdinalIgnoreCase) >= 0 &&
                name.IndexOf("Bluetooth", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return deviceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) ||
                   deviceId.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase);
        }

        static bool NeedsDriverUpdate(BluetoothAdapterInfo adapter)
        {
            if (adapter == null) return false;
            if (adapter.ErrorCode != 0) return true;
            if (string.IsNullOrEmpty(adapter.DriverVersion)) return true;
            if (!string.Equals(adapter.Status, "OK", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(adapter.Status))
                return true;
            return IsKnownOldDriver(adapter);
        }

        static bool IsKnownOldDriver(BluetoothAdapterInfo adapter)
        {
            string name = adapter.Name ?? "";
            string version = adapter.DriverVersion ?? "";
            bool mediatek = name.IndexOf("RZ616", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("MediaTek", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            (adapter.DeviceId ?? "").IndexOf("VID_0E8D", StringComparison.OrdinalIgnoreCase) >= 0;
            if (mediatek &&
                (version.StartsWith("1.1038", StringComparison.OrdinalIgnoreCase) ||
                 version.StartsWith("1.10", StringComparison.OrdinalIgnoreCase)))
                return true;
            return false;
        }

        static string VendorUrl(BluetoothAdapterInfo adapter)
        {
            string text = ((adapter.Name ?? "") + " " + (adapter.Manufacturer ?? "") + " " + (adapter.DeviceId ?? "")).ToLowerInvariant();
            if (text.IndexOf("intel", StringComparison.Ordinal) >= 0)
                return "https://www.intel.com/content/www/us/en/download/19351/intel-wireless-bluetooth-for-windows-10-and-windows-11.html";
            if (text.IndexOf("realtek", StringComparison.Ordinal) >= 0)
                return "https://www.realtek.com/Download/List?cate_id=593";
            if (text.IndexOf("mediatek", StringComparison.Ordinal) >= 0 ||
                text.IndexOf("rz616", StringComparison.Ordinal) >= 0 ||
                text.IndexOf("vid_0e8d", StringComparison.Ordinal) >= 0)
                return "https://www.catalog.update.microsoft.com/Search.aspx?q=MediaTek%20Bluetooth";
            if (text.IndexOf("qualcomm", StringComparison.Ordinal) >= 0 ||
                text.IndexOf("atheros", StringComparison.Ordinal) >= 0)
                return "https://www.catalog.update.microsoft.com/Search.aspx?q=Qualcomm%20Bluetooth";
            return "";
        }

        static string ReadDriverVersion(string deviceId)
        {
            try
            {
                string keyPath = @"SYSTEM\CurrentControlSet\Enum\" + deviceId;
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(keyPath))
                {
                    if (key == null) return "";
                    object driver = key.GetValue("Driver");
                    if (driver == null) return "";
                    using (RegistryKey drv = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + driver))
                    {
                        if (drv == null) return "";
                        return Convert.ToString(drv.GetValue("DriverVersion"));
                    }
                }
            }
            catch
            {
                return "";
            }
        }

        static string PowerHint(string deviceId)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM MSPower_DeviceEnable"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string instance = Convert.ToString(obj["InstanceName"]);
                        if (string.IsNullOrEmpty(instance)) continue;
                        if (instance.IndexOf(deviceId, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            bool enabled = Convert.ToBoolean(obj["Enable"]);
                            return enabled ? Loc.T("PowerSaveOn") : Loc.T("PowerSaveOff");
                        }
                    }
                }
            }
            catch
            {
            }
            return Loc.T("PowerSaveUnknown");
        }
    }
}
