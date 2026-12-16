#define _UNICODE
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shellapi.h>
#include <strsafe.h>

#define TRAY_CLASS L"Checkpoint.GamingTray.02"
#define WAKE_EVENT L"Local\\Checkpoint.Wake.02"
#define TRAY_MSG (WM_APP+1)
#define ORIGIN L"chrome-extension://nbdldjgmjhcikdcpaohalnjbgoihfoan/"
#define FIREFOX_ID L"checkpoint@local.checkpoint.workspace"

static WCHAR desktop[MAX_PATH];
static NOTIFYICONDATAW icon;
static UINT restart;
static HANDLE wake;
static BOOL startup;
static BOOL registered[2048];

static void loadKeys(HWND window){
    WCHAR path[MAX_PATH];
    DWORD n=GetEnvironmentVariable(L"LOCALAPPDATA",path,ARRAYSIZE(path));
    if(!n || n>=ARRAYSIZE(path) || FAILED(StringCchCat(path,ARRAYSIZE(path),L"\\Checkpoint\\workspace.keys")))return;
    HANDLE file=CreateFile(path,GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_DELETE,NULL,OPEN_EXISTING,0,NULL);
    if(file==INVALID_HANDLE_VALUE)return;
    BYTE keys[216];
    BOOL ok=ReadFile(file,keys,sizeof(keys),&n,NULL);
    CloseHandle(file);
    if(!ok || (n&1))return;
    for(DWORD i=0;i<n;i+=2){
        UINT mods=keys[i],key=keys[i+1],id=(mods<<8)|key;
        if((mods==3 || mods==6 || mods==7) && ((key>='0' && key<='9') || (key>='A' && key<='Z')))
            registered[id]=RegisterHotKey(window,id,mods|0x4000,key);
    }
}

static LRESULT CALLBACK TrayProc(HWND hwnd,UINT msg,WPARAM key,LPARAM value) {
    if(msg==WM_HOTKEY && startup && key<ARRAYSIZE(registered) && registered[key]){
        WCHAR command[MAX_PATH+40];
        STARTUPINFOW si={sizeof(si)};
        PROCESS_INFORMATION pi;
        if(SUCCEEDED(StringCchPrintf(command,ARRAYSIZE(command),L"\"%s\" --tray-launch %u",desktop,(UINT)key)) &&
           CreateProcess(desktop,command,NULL,NULL,FALSE,CREATE_NO_WINDOW,NULL,NULL,&si,&pi)){
            CloseHandle(pi.hThread);
            CloseHandle(pi.hProcess);
        }
        return 0;
    }
    if (msg==TRAY_MSG) {
        BOOL open=value==WM_LBUTTONUP;
        if (value==WM_RBUTTONUP) {
            POINT pos;
            GetCursorPos(&pos);
            HMENU menu=CreatePopupMenu();
            AppendMenu(menu,MF_STRING,1,L"Open Plyfinch");
            AppendMenu(menu,MF_STRING,2,startup?L"Quit Plyfinch":L"Quit and keep session saved");
            SetForegroundWindow(hwnd);
            UINT choice=TrackPopupMenu(menu,TPM_RETURNCMD|TPM_RIGHTBUTTON,pos.x,pos.y,0,hwnd,NULL);
            DestroyMenu(menu);
            if(choice==2)DestroyWindow(hwnd);
            open=choice==1;
        }
        if(open){
            STARTUPINFOW si={sizeof(si)};
            PROCESS_INFORMATION pi;
            if(CreateProcess(desktop,NULL,NULL,NULL,FALSE,0,NULL,NULL,&si,&pi)){
                CloseHandle(pi.hThread);
                CloseHandle(pi.hProcess);
            } else MessageBox(hwnd,L"Open Plyfinch.exe in the app folder to restore.",L"Plyfinch",MB_OK);
        }
        return 0;
    }
    if(msg==WM_DESTROY){
        Shell_NotifyIcon(NIM_DELETE,&icon);
        SetEvent(wake);
        PostQuitMessage(0);
        return 0;
    }
    if(msg==restart && restart)Shell_NotifyIcon(NIM_ADD,&icon);
    return DefWindowProc(hwnd,msg,key,value);
}

static int tray(HINSTANCE instance,LPCWSTR readyName){
    startup=readyName==NULL;
    HANDLE ready=startup?NULL:OpenEvent(EVENT_MODIFY_STATE,FALSE,readyName);
    if(startup && OpenMutex(SYNCHRONIZE,FALSE,L"Local\\Checkpoint-Workspace-01"))return 0;
    if((!startup && !ready) || FindWindow(TRAY_CLASS,NULL))return 1;
    wake=CreateEvent(NULL,TRUE,FALSE,WAKE_EVENT);
    if(!wake)return 1;
    ResetEvent(wake);
    WNDCLASS wc={0};
    wc.lpfnWndProc=TrayProc; wc.hInstance=instance; wc.lpszClassName=TRAY_CLASS;
    if(!RegisterClass(&wc))return 1;
    HWND hwnd=CreateWindow(TRAY_CLASS,L"Plyfinch",0,0,0,0,0,NULL,NULL,instance,NULL);
    if(!hwnd)return 1;
    restart=RegisterWindowMessage(L"TaskbarCreated");
    icon.cbSize=sizeof(icon); icon.hWnd=hwnd; icon.uID=1;
    icon.uFlags=NIF_ICON|NIF_MESSAGE|NIF_TIP;
    icon.uCallbackMessage=TRAY_MSG;
    if(ExtractIconEx(desktop,0,NULL,&icon.hIcon,1)!=1) icon.hIcon=LoadIcon(NULL,IDI_APPLICATION);
    StringCchCopy(icon.szTip,ARRAYSIZE(icon.szTip),startup?L"Plyfinch · Click to open your workspaces.":L"Plyfinch · Workspace saved. Click to return.");
    if(!Shell_NotifyIcon(NIM_ADD,&icon))return 1;
    if(startup)loadKeys(hwnd);
    if(ready){SetEvent(ready); CloseHandle(ready);}
    MSG message;
    while(GetMessage(&message,NULL,0,0)>0){
        TranslateMessage(&message); DispatchMessage(&message);
    }
    return 0;
}

// A relay only forwards complete browser frames. While the dashboard is gone,
// no snapshots are held here and both threads wait on OS handles.
static HANDLE channel=INVALID_HANDLE_VALUE;
static SRWLOCK lock=SRWLOCK_INIT;
// Separate overlapped requests let Chrome send a profile announcement while
// the other thread is still waiting for its first desktop command.
static BOOL pipeIO(HANDLE pipe,BYTE *bytes,DWORD count,DWORD *done,BOOL write){
    OVERLAPPED operation={0};
    operation.hEvent=CreateEvent(NULL,TRUE,FALSE,NULL);
    if(!operation.hEvent)return FALSE;
    BOOL ok=write?WriteFile(pipe,bytes,count,done,&operation):ReadFile(pipe,bytes,count,done,&operation);
    if(!ok && GetLastError()==ERROR_IO_PENDING)
        ok=GetOverlappedResult(pipe,&operation,done,TRUE);
    CloseHandle(operation.hEvent);
    return ok;
}
static BOOL transfer(HANDLE h,BYTE *bytes,DWORD count,BOOL write){
    while(count){
        DWORD n=0;
        BOOL ok=write?WriteFile(h,bytes,count,&n,NULL):ReadFile(h,bytes,count,&n,NULL);
        if(!ok||!n)return FALSE;
        bytes+=n; count-=n;
    }
    return TRUE;
}
static DWORD WINAPI fromChrome(void *unused){
    (void)unused;
    HANDLE input=GetStdHandle(STD_INPUT_HANDLE);
    DWORD len;
    while(transfer(input,(BYTE*)&len,sizeof(len),FALSE) && len && len<=1000000){
        BYTE *frame=VirtualAlloc(NULL,len+4,MEM_COMMIT|MEM_RESERVE,PAGE_READWRITE);
        if(!frame || !transfer(input,frame+4,len,FALSE))break;
        CopyMemory(frame,&len,4);
        AcquireSRWLockShared(&lock);
        DWORD sent=0;
        if(channel!=INVALID_HANDLE_VALUE && (!pipeIO(channel,frame,len+4,&sent,TRUE)||sent!=len+4))
            CancelIoEx(channel,NULL);
        ReleaseSRWLockShared(&lock);
        VirtualFree(frame,0,MEM_RELEASE);
    }
    ExitProcess(0);
}
static HANDLE connectDesktop(void){
    WCHAR pipe[96],path[MAX_PATH];
    DWORD sid;
    if(!ProcessIdToSessionId(GetCurrentProcessId(),&sid))return INVALID_HANDLE_VALUE;
    StringCchPrintf(pipe,ARRAYSIZE(pipe),L"\\\\.\\pipe\\Checkpoint-%lu",sid);
    for(int attempt=0;attempt<60;attempt++){
        HANDLE h=CreateFile(pipe,GENERIC_READ|GENERIC_WRITE,0,NULL,OPEN_EXISTING,
                            FILE_FLAG_OVERLAPPED|SECURITY_SQOS_PRESENT|SECURITY_IDENTIFICATION,NULL);
        if(h!=INVALID_HANDLE_VALUE){
            ULONG pid=0;
            DWORD n=ARRAYSIZE(path);
            HANDLE process=GetNamedPipeServerProcessId(h,&pid)?OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid):NULL;
            BOOL valid=process && QueryFullProcessImageName(process,0,path,&n) && !lstrcmpi(path,desktop);
            if(process)CloseHandle(process);
            if(valid)return h;
            CloseHandle(h);
            break;
        }
        Sleep(50);
    }
    return INVALID_HANDLE_VALUE;
}
static int relay(void){
    HANDLE output=GetStdHandle(STD_OUTPUT_HANDLE);
    BOOL first=TRUE;
    for(;;){
        HANDLE wait=OpenEvent(SYNCHRONIZE,FALSE,WAKE_EVENT);
        if(wait){
            WaitForSingleObject(wait,INFINITE);
            CloseHandle(wait);
        } else if(!first)return 0;
        HANDLE pipe=connectDesktop();
        if(pipe==INVALID_HANDLE_VALUE)return 1;
        AcquireSRWLockExclusive(&lock);
        channel=pipe;
        ReleaseSRWLockExclusive(&lock);
        if(first){
            HANDLE thread=CreateThread(NULL,0,fromChrome,NULL,0,NULL);
            if(!thread)return 1;
            CloseHandle(thread);
            first=FALSE;
        }else{
            BYTE identify[]="{\"command\":\"identify\"}";
            DWORD len=sizeof(identify)-1;
            if(!transfer(output,(BYTE*)&len,4,TRUE)||!transfer(output,identify,len,TRUE))return 1;
        }
        BYTE bytes[8192];
        DWORD n;
        while(pipeIO(pipe,bytes,sizeof(bytes),&n,FALSE)&&n)
            if(!transfer(output,bytes,n,TRUE))return 0;
        AcquireSRWLockExclusive(&lock);
        channel=INVALID_HANDLE_VALUE;
        CloseHandle(pipe);
        ReleaseSRWLockExclusive(&lock);
    }
}
int WINAPI wWinMain(HINSTANCE instance,HINSTANCE prev,LPWSTR cmd,int show){
    (void)prev;(void)cmd;(void)show;
    DWORD n=GetModuleFileName(NULL,desktop,MAX_PATH);
    if(!n||n>=MAX_PATH)return 1;
    while(n && desktop[n-1]!=L'\\')--n;
    if(!n||FAILED(StringCchCopy(desktop+n,MAX_PATH-n,L"Plyfinch.exe")))return 1;
    int argc=0;
    LPWSTR *argv=CommandLineToArgvW(GetCommandLine(),&argc);
    if(argv && argc==2 && !lstrcmp(argv[1],L"--startup"))return tray(instance,NULL);
    if(argv && argc==3 && !lstrcmp(argv[1],L"--tray"))return tray(instance,argv[2]);
    if(argv && argc>=2 && !lstrcmp(argv[1],ORIGIN))return relay();
    // Firefox provides the native manifest path first, followed by the add-on ID.
    if(argv && argc>=3 && !lstrcmp(argv[2],FIREFOX_ID)){
        const WCHAR manifest[]=L"\\native-host-firefox.json";
        int offset=lstrlen(argv[1])-(int)ARRAYSIZE(manifest)+1;
        if(offset>0 && !lstrcmpi(argv[1]+offset,manifest))return relay();
    }
    return 1;
}
