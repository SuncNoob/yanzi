<img src="docs/yanzi.png" width="96" alt="">

# 燕子 yanzi

燕子是停在 Windows 任务栏上的一只小鸟。你写一句要做的事，它自己动手做完：打开程序和网页、读表格和文件、算数、填写、改名、保存。

> 把 D:\考勤\十一月.xlsx 里每个人的迟到次数算出来，存成 D:\考勤\迟到.csv，表头是 姓名,次数

- 接任何兼容 OpenAI 接口的模型网关：大模型规划和检查，快模型看屏幕。
- 数字由程序取、程序算，每一步都核对。
- 你动鼠标键盘它就等，连按两次 Esc 它就停。
- 一个 1.3 MB 的 exe，没有第三方依赖。

**[架构和技术特点](docs/architecture.md)** · [使用说明](使用说明.txt)

现在是 0.9 测试版。没见过的小任务，第一次做对的大约五道里四道，它说「做好了」也可能是错的。不要拿它做重要的事，也不要用在只有一份的文件上。

## 编译

要 64 位的 Windows 11 或 Windows Server 2025。用系统自带的编译器，不用装别的东西：

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

编好的 `yanzi.exe` 在同一个文件夹。双击打开，填网关地址、密钥和两个模型的名字，再点任务栏上的小鸟写任务。

## 检查

改了代码，先编译再跑一遍。不用模型，不用联网，也不动你的屏幕：

```powershell
powershell -ExecutionPolicy Bypass -File tests\all.ps1
```

## 数据去了哪里

- 做任务时，屏幕画面和读到的文字发给你填的那个网关，不发给别处。
- 密钥由 Windows 加密，存在程序文件夹的 `key.bin`，只有这个账号打得开。
- 每次任务的画面和步骤记在 `runs`，里面可能有你的内容，发给别人之前先看一眼。
- 开发时可以用环境变量 `WUYING_AI_URL` 和 `WUYING_AI_KEY` 代替设置窗口。燕子打开的程序会继承它们，多人共用的机器上不要这样用。

## 许可证

[MIT](LICENSE)

## In English

yanzi ("swallow") is a computer-use agent for Windows. It reads the screen through the accessibility interface, lets the model write short action lines that run while the next one is still being written, does all copying and arithmetic itself, and verifies every step. It works with any OpenAI-compatible gateway, builds with the C# compiler that ships with Windows, and has no dependencies. The interface and the prompts are in Chinese; the code comments are in English. MIT licensed.
