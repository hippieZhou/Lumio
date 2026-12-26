# iStoreOS 部署与配置 rtp2httpd 完整指南

## 1. 概述

`rtp2httpd` 是一款基于纯 C 语言编写的高性能 IPTV 流媒体转发服务，能够将运营商专网的 **RTP/UDP 组播流** 与 **RTSP 时移/回看流** 转换为标准的 **HTTP 单播流**（兼容 `udpxy` 协议格式），并原生支持运营商 **FCC（Fast Channel Change）快速切台协议**、RTP 乱序重排与前向纠错（FEC）。

在 iStoreOS 上部署 `rtp2httpd` 后，局域网内的电脑（如 WinUI 3 / VLC 播放器）、手机、智能电视均可通过普通 HTTP 协议稳定观看运营商组播 IPTV，无需折腾复杂的客户端多网卡路由。

---

## 2. 安装 rtp2httpd

登录 iStoreOS 管理后台，打开 **服务 -> 终端 (TTYD)**（或通过 SSH 连接 `ssh root@<iStoreOS_IP>`），确认系统架构并安装。

### 方式一：通过 OPKG 软件源安装（推荐）

```bash
opkg update
opkg install rtp2httpd luci-app-rtp2httpd luci-i18n-rtp2httpd-zh-cn
```

* **验证方法**：刷新 iStoreOS 网页后台，左侧菜单 **服务 (Services)** 下出现 **rtp2httpd** 配置入口；或在终端运行 `rtp2httpd -v` 能正确输出版本号。

### 方式二：手动上传 `.ipk` 安装包

若当前软件源未收录该包，可前往 [rtp2httpd Releases](https://github.com/stackia/rtp2httpd/releases) 下载对应架构的 `.ipk` 安装包（通过 `uname -m` 确认架构：`x86_64` 对应软路由，`aarch64` 对应 ARM 设备）：

1. 打开 iStoreOS 后台 **系统 -> 文件传输**，将下载的 `.ipk` 文件上传至 `/tmp` 目录。
2. 在终端执行安装：
   ```bash
   opkg install /tmp/*rtp2httpd*.ipk
   ```

---

## 3. 确认网络拓扑与 IPTV 上游接口

在终端运行以下命令查看当前已激活的网卡接口与 IPv4 地址：

```bash
ip -4 addr show
```

根据输出的网络接口情况，匹配对应的接入方案：

### 场景 A：单臂路由 / 旁路由模式（组播已打通至内网）
* **特征**：输出中仅包含 `br-lan`（如 `192.168.1.108`），且主路由或光猫已将组播流量转发至局域网。
* **上游接口填写**：`br-lan`

### 场景 B：双网口独立接入（推荐，物理隔离）
* **步骤**：用网线连接光猫的 **IPTV 专用口** 与 iStoreOS 的空闲网口（如 `eth1`）。
* 打开 **网络 -> 接口 -> 添加新接口**：
  * **名称**：`iptv`
  * **协议**：`DHCP 客户端`（部分地区或静态/不配置协议均可）
  * **设备**：选择对应的物理网口（如 `eth1`）
  * **防火墙设置**：分配至独立区域（如新建 `iptv` 区域）
* **上游接口填写**：`eth1`（或 `iptv`）

### 场景 C：单线复用（VLAN 子接口）
* **步骤**：光猫将上网 VLAN 与 IPTV VLAN（如 `43` 或 `85`）通过 Trunk 口输出至 iStoreOS 单网口。
* 打开 **网络 -> 接口 -> 添加新接口**，在设备下拉框底部手动输入带 VLAN 号的子接口名（如 `eth0.43` 或 `eth0.85`）。
* **上游接口填写**：`eth0.43`（替换为实际 VLAN ID）

---

## 4. 核心参数配置

### 方式一：LuCI 图形界面配置（服务 -> rtp2httpd）

1. **启用 (Enable)**：勾选开启。
2. **监听端口 (Port)**：默认 `5140`（可按需修改）。
3. **上游接口 (Upstream Interface)**：填入第 3 步确认的接口名称（如 `br-lan` 或 `eth1`）。
4. **最大并发客户端数 (Max Clients)**：建议设为 **`8`**（若客户端使用双实例预加载热切换，瞬时存在 2 路连接，设为 `8` 可留足并发余量）。
5. **状态页面 (Status Page)**：勾选开启（用于监控实时流量与连接状态）。
6. 点击 **保存并应用 (Save & Apply)**。

### 方式二：UCI 命令行配置

```bash
uci set rtp2httpd.@rtp2httpd[0].disabled='0'
uci set rtp2httpd.@rtp2httpd[0].port='5140'
uci set rtp2httpd.@rtp2httpd[0].upstream_interface='br-lan'
uci set rtp2httpd.@rtp2httpd[0].maxclients='8'
uci commit rtp2httpd
/etc/init.d/rtp2httpd restart
```

* **验证方法**：执行 `netstat -tulnp | grep 5140`，看到 `rtp2httpd` 进程正在监听 `0.0.0.0:5140`。

---

## 5. 关键网络加固（防止 Wi-Fi 泛洪与防火墙拦截）

### 5.1 开启 IGMP 嗅探（绑定 `br-lan` 时必做）
若上游接口绑定在 `br-lan` 上，组播 UDP 包默认会向所有 LAN 口与无线 AP 泛洪，极易导致家里 Wi-Fi 卡顿或断流。务必开启网桥的 IGMP 嗅探：

* **图形界面**：打开 **网络 -> 接口 -> 顶部切换到「设备 (Devices)」标签页 -> 找到 `br-lan` 点击「配置」 -> 高级设备选项 -> 勾选「启用 IGMP 嗅探 (Enable IGMP snooping)」 -> 保存并应用**。
* **命令行一键开启**：
  ```bash
  uci set network.@device[0].igmp_snooping='1'
  uci commit network
  /etc/init.d/network reload
  ```
* **验证方法**：执行 `cat /sys/class/net/br-lan/bridge/multicast_snooping`，输出为 **`1`** 即生效。

### 5.2 检查防火墙放行规则
打开 **网络 -> 防火墙**：
* 确保 `lan` 区域的 **入站数据 (Input)** 为 `接受 (Accept)`，允许局域网设备访问 `5140` 端口。
* 若 IPTV 走独立接口并划分在单独的防火墙区域（如 `iptv`），需在 **通信规则 (Traffic Rules)** 中放行来自该区域的 **IGMP** 协议与组播端口 **UDP** 流量进入路由器本机（Input）。

---

## 6. 连通性测试与排障

### 6.1 访问 Web 状态监控面板
在局域网电脑浏览器中打开：
```text
http://<iStoreOS_IP>:5140/status
```
页面正常显示运行状态与最大并发数（如 `Max Clients: 8`），即表明服务与防火墙配置无误。

### 6.2 终端流数据下载实测
在 iStoreOS 终端运行以下命令（将 `239.x.x.x:xxxx` 替换为当地运营商的有效频道组播地址）：
```bash
curl -m 3 -o /dev/null -w "速度: %{speed_download} B/s, 已下载: %{size_download} 字节\n" "http://127.0.0.1:5140/rtp/239.x.x.x:xxxx"
```
* **正常结果**：3 秒内显示下载了数百 KB 至数 MB 数据。
* **异常排查**：若显示 `已下载: 0 字节` 并超时，运行抓包命令检查当前接口是否有真实组播视频帧（包长通常为 `1316` 或 `1328` 字节，注意排除 `239.255.255.250` 的局域网 SSDP 杂音）：
  ```bash
  tcpdump -i br-lan -n "udp and dst net 224.0.0.0/4 and not dst host 239.255.255.250 and greater 1300" -c 10
  ```

---

## 7. URL 转换规则与播放器集成

`rtp2httpd` 启动后，所有原始组播/回看链接按以下映射规则转换为 HTTP 单播地址：

| 原始协议格式 | 转换后的 HTTP 代理格式 | 说明 |
| :--- | :--- | :--- |
| `rtp://239.x.x.x:xxxx` | `http://<iStoreOS_IP>:5140/rtp/239.x.x.x:xxxx` | 标准 RTP 组播流 |
| `rtp://@239.x.x.x:xxxx` | `http://<iStoreOS_IP>:5140/rtp/239.x.x.x:xxxx` | 需去除 `@` 符号 |
| `udp://239.x.x.x:xxxx` | `http://<iStoreOS_IP>:5140/udp/239.x.x.x:xxxx` | 纯 UDP 组播流 |
| `rtsp://...` | `http://<iStoreOS_IP>:5140/rtsp/...` | 运营商 RTSP 时移/回看流 |

### 启用 FCC 极速切台（可选）
若当地运营商支持 FCC 快速切台协议，只需在转换后的 URL 末尾追加 `?fcc=<FCC服务器IP:端口>` 参数：
```text
http://192.168.1.108:5140/rtp/239.x.x.x:xxxx?fcc=10.255.14.1:8027
```

### 客户端播放缓冲建议
由于 `rtp2httpd` 已在路由器端完成乱序重排与 FEC 纠错，局域网内输出的是低抖动 HTTP-TS 流。在 VLC 或自研播放器（如 `LibVLCSharp`）中可将起播缓冲调低以获得接近机顶盒的切台响应速度：
* `:network-caching=350`（常规默认 `1000`）
* `:live-caching=300`