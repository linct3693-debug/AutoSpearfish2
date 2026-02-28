# AutoSpearfish

> 自動移動至叉魚採集點的 Dalamud 插件  
> Final Fantasy XIV 繁體中文伺服器 · Dalamud API Level 12

---

## 🚀 使用 GitHub Actions 取得 DLL（免安裝開發環境）

### 步驟一：建立 GitHub 儲存庫

1. 前往 [github.com](https://github.com) 登入，點選右上角 **＋ → New repository**
2. 名稱填入 `AutoSpearfish`，設為 **Public** 或 **Private** 皆可
3. 點選 **Create repository**

### 步驟二：上傳原始碼

**方法 A：網頁上傳（最簡單）**
1. 在新建的儲存庫頁面，點選 **uploading an existing file**
2. 將解壓後的所有資料夾與檔案拖曳上傳（**包含 `.github` 資料夾**）
3. 點選 **Commit changes**

**方法 B：使用 Git**
```bash
cd AutoSpearfish
git init
git add .
git commit -m "Initial commit"
git remote add origin https://github.com/你的帳號/AutoSpearfish.git
git push -u origin main
```

### 步驟三：等待自動建置

1. 推送後前往 GitHub 儲存庫，點選上方 **Actions** 頁籤
2. 可以看到 `Build AutoSpearfish Plugin` 工作流程執行中
3. 等待約 **2~5 分鐘**，出現綠色 ✅ 表示成功

### 步驟四：下載 DLL

1. 點選已完成的 Actions 執行記錄
2. 頁面下方 **Artifacts** 區塊點選 `AutoSpearfish-xxxxxxx` 下載 ZIP
3. 解壓後取得：
   ```
   AutoSpearfish.dll
   AutoSpearfish.json
   AutoSpearfish.deps.json
   ECommons.dll
   ```

### 步驟五：安裝插件

將所有檔案放入：
```
%AppData%\XIVLauncher\installedPlugins\AutoSpearfish\
```
遊戲內 `/xlplugins` → **已安裝** → 重新載入。

---

## 🔄 更新 / 重新建置

修改程式碼後重新推送到 GitHub，Actions 自動重新編譯，再次下載 Artifact 即可。

---

## 📦 建立正式版本（Release）

```bash
git tag v1.0.0
git push origin v1.0.0
```
GitHub 會自動建立 Release 並附上 DLL 下載連結。

---

## ⚙️ 前置插件需求

| 插件 | 功能 | 來源 |
|------|------|------|
| **vnavmesh** | 同地圖 navmesh 移動 | PunishXIV Repo |
| **Lifestream** | 跨地圖傳送 | PunishXIV Repo |

---

## 指令

```
/aspearfish 或 /asf   開啟主視窗
/asf on               啟用自動採集
/asf off              停用插件
/asf stop             停止目前移動
```

---

## 目錄結構

```
AutoSpearfish/
├── .github/workflows/build.yml   ← GitHub Actions 工作流程
├── Plugin.cs
├── AutoSpearfish.json
├── AutoSpearfish.csproj
├── nuget.config
├── Config/PluginConfig.cs
├── IPC/VnavmeshIPC.cs
├── IPC/LifestreamIPC.cs
├── Modules/NavigationManager.cs
├── Modules/SpearfishManager.cs
└── UI/MainWindow.cs
```
