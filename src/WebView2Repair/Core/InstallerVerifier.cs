using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace WebView2Repair.Core;

/// <summary>校验下载到的安装包必须带有有效的 Microsoft Corporation 数字签名。</summary>
public static class InstallerVerifier
{
    private static readonly Guid WinTrustActionGenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    public static bool Verify(string path, out string detail)
    {
        detail = "";
        try
        {
            if (!File.Exists(path))
            {
                detail = Loc.T("verify_file_missing");
                return false;
            }

            var fileInfo = new FileInfo(path);
            if (fileInfo.Length < 100_000)
            {
                detail = Loc.F("verify_size_abnormal", fileInfo.Length);
                return false;
            }

            var vi = FileVersionInfo.GetVersionInfo(path);
            if (!string.Equals(vi.CompanyName, "Microsoft Corporation", StringComparison.OrdinalIgnoreCase))
            {
                detail = Loc.F("verify_company_mismatch", vi.CompanyName ?? "");
                return false;
            }

            var productOk = (vi.ProductName?.Contains("Microsoft Edge Update", StringComparison.OrdinalIgnoreCase) ?? false)
                            || (vi.FileDescription?.Contains("Microsoft Edge Update", StringComparison.OrdinalIgnoreCase) ?? false);
            if (!productOk)
            {
                detail = Loc.F("verify_product_mismatch", vi.ProductName ?? "", vi.FileDescription ?? "");
                return false;
            }

            X509Certificate signer;
            try
            {
                signer = X509Certificate.CreateFromSignedFile(path);
            }
            catch (Exception ex)
            {
                detail = Loc.F("verify_no_signature", ex.Message);
                return false;
            }

            var signerSubject = "";
            using (signer)
            {
                signerSubject = signer.Subject;
                if (!signerSubject.Contains("CN=Microsoft Corporation", StringComparison.OrdinalIgnoreCase) ||
                    !signerSubject.Contains("O=Microsoft Corporation", StringComparison.OrdinalIgnoreCase))
                {
                    detail = Loc.F("verify_signer_mismatch", signerSubject);
                    return false;
                }
            }

            var hr = VerifyTrust(path);
            if (hr != 0)
            {
                detail = Loc.F("verify_trust_failed", unchecked((uint)hr));
                return false;
            }

            detail = Loc.F("verify_valid", signerSubject, vi.ProductName ?? "", vi.FileVersion ?? "");
            return true;
        }
        catch (Exception ex)
        {
            detail = Loc.F("verify_exception", ex.Message);
            return false;
        }
    }

    private static int VerifyTrust(string path)
    {
        var action = WinTrustActionGenericVerifyV2;
        var pathPtr = IntPtr.Zero;
        var fileInfoPtr = IntPtr.Zero;
        var dataPtr = IntPtr.Zero;
        try
        {
            pathPtr = Marshal.StringToCoTaskMemUni(path);

            var fileInfo = new NativeMethods.WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf<NativeMethods.WINTRUST_FILE_INFO>(),
                pcwszFilePath = pathPtr,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero
            };
            fileInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<NativeMethods.WINTRUST_FILE_INFO>());
            Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

            var data = new NativeMethods.WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf<NativeMethods.WINTRUST_DATA>(),
                dwUIChoice = NativeMethods.WTD_UI_NONE,
                fdwRevocationChecks = NativeMethods.WTD_REVOKE_NONE,
                dwUnionChoice = NativeMethods.WTD_CHOICE_FILE,
                pFile = fileInfoPtr,
                dwStateAction = NativeMethods.WTD_STATEACTION_VERIFY,
                dwProvFlags = NativeMethods.WTD_CACHE_ONLY_URL_RETRIEVAL
            };
            dataPtr = Marshal.AllocHGlobal(Marshal.SizeOf<NativeMethods.WINTRUST_DATA>());
            Marshal.StructureToPtr(data, dataPtr, false);

            var hr = NativeMethods.WinVerifyTrust(IntPtr.Zero, ref action, dataPtr);

            // WinVerifyTrust 可能会在结构体中写回状态句柄，必须读回后再以 CLOSE 释放，否则会泄漏验证状态。
            var stateData = Marshal.PtrToStructure<NativeMethods.WINTRUST_DATA>(dataPtr);
            stateData.dwStateAction = NativeMethods.WTD_STATEACTION_CLOSE;
            Marshal.StructureToPtr(stateData, dataPtr, false);
            NativeMethods.WinVerifyTrust(IntPtr.Zero, ref action, dataPtr);

            return hr;
        }
        finally
        {
            if (fileInfoPtr != IntPtr.Zero) Marshal.FreeHGlobal(fileInfoPtr);
            if (dataPtr != IntPtr.Zero) Marshal.FreeHGlobal(dataPtr);
            if (pathPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(pathPtr);
        }
    }
}