// STORM LINK. Private stdin/stdout channel to the launcher. No Windows adapter,
// named pipe, local proxy, system route, DNS settings or WireGuard service.
package main

import (
	"bufio"
	"context"
	"encoding/base64"
	"encoding/hex"
	"encoding/json"
	"fmt"
	"net"
	"net/netip"
	"os"
	"strconv"
	"strings"
	"sync"
	"time"

	"golang.zx2c4.com/wireguard/conn"
	"golang.zx2c4.com/wireguard/device"
	"golang.zx2c4.com/wireguard/tun/netstack"
)

const port = 42872

var pool = netip.MustParsePrefix("192.168.60.0/24")

func valid(a netip.Addr) bool { return pool.Contains(a) && a.As4()[3] != 0 && a.As4()[3] != 255 }

type config struct {
	Address, Endpoint, Private, Public, Psk string
	Listen                                  int
}
type frame struct {
	Op    string `json:"op"`
	ID    int    `json:"id,omitempty"`
	IP    string `json:"ip,omitempty"`
	Data  []byte `json:"data,omitempty"`
	Stamp int64  `json:"stamp,omitempty"`
}

var out = json.NewEncoder(os.Stdout)
var write sync.Mutex

func emit(m frame) {
	write.Lock()
	defer write.Unlock()
	if out.Encode(m) != nil {
		os.Exit(0)
	}
}
func key(s string) string {
	b, e := base64.StdEncoding.DecodeString(s)
	if e != nil || len(b) != 32 {
		os.Exit(2)
	}
	return hex.EncodeToString(b)
}

type bridge struct {
	mu      sync.Mutex
	streams map[int]net.Conn
	net     *netstack.Net
	local   netip.Addr
}

func (b *bridge) drop(id int) {
	b.mu.Lock()
	c, ok := b.streams[id]
	delete(b.streams, id)
	b.mu.Unlock()
	if c != nil {
		c.Close()
	}
	if ok {
		emit(frame{Op: "end", ID: id})
	}
}
func (b *bridge) run(id int, ip netip.Addr, c net.Conn) {
	defer b.drop(id)
	if c == nil {
		ctx, cancel := context.WithTimeout(context.Background(), 4*time.Second)
		defer cancel()
		remote, err := b.net.DialContextTCPAddrPort(ctx, netip.AddrPortFrom(ip, port))
		if err != nil {
			return
		}
		c = remote
	}
	b.mu.Lock()
	if _, ok := b.streams[id]; !ok {
		b.mu.Unlock()
		c.Close()
		return
	}
	b.streams[id] = c
	b.mu.Unlock()
	c.SetDeadline(time.Now().Add(15 * time.Second))
	emit(frame{Op: "open", ID: id, IP: ip.String()})
	buf := make([]byte, 16384)
	for {
		n, e := c.Read(buf)
		if n > 0 {
			emit(frame{Op: "data", ID: id, Data: buf[:n]})
		}
		if e != nil {
			return
		}
	}
}
func (b *bridge) start(id int, ip netip.Addr, c net.Conn) {
	b.mu.Lock()
	_, exists := b.streams[id]
	if !valid(ip) || ip == b.local || len(b.streams) >= 28 || exists {
		b.mu.Unlock()
		if c != nil {
			c.Close()
		} else {
			emit(frame{Op: "end", ID: id})
		}
		return
	}
	b.streams[id] = c
	b.mu.Unlock()
	go b.run(id, ip, c)
}
func monitor(d *device.Device) {
	var stamp int64
	for {
		state, e := d.IpcGet()
		if e != nil {
			return
		}
		for _, line := range strings.Split(state, "\n") {
			if v, ok := strings.CutPrefix(line, "last_handshake_time_sec="); ok {
				if t, err := strconv.ParseInt(v, 10, 64); err == nil && t > stamp {
					stamp = t
					emit(frame{Op: "handshake", Stamp: t})
				}
			}
		}
		time.Sleep(time.Second)
	}
}
func main() {
	input := bufio.NewScanner(os.Stdin)
	var cfg config
	if !input.Scan() || json.Unmarshal(input.Bytes(), &cfg) != nil {
		return
	}
	ip, err := netip.ParseAddr(cfg.Address)
	if err != nil || !valid(ip) {
		return
	}
	endpoint, err := net.ResolveUDPAddr("udp4", cfg.Endpoint)
	if err != nil || endpoint.Port <= 0 || endpoint.IP.IsUnspecified() || endpoint.IP.IsMulticast() {
		return
	}
	tun, stack, err := netstack.CreateNetTUN([]netip.Addr{ip}, nil, 1280)
	if err != nil {
		return
	}
	d := device.NewDevice(tun, conn.NewStdNetBind(), device.NewLogger(device.LogLevelSilent, ""))
	defer d.Close()
	options := fmt.Sprintf("private_key=%s\nlisten_port=%d\npublic_key=%s\nendpoint=%s\nallowed_ip=%s\npersistent_keepalive_interval=25\n", key(cfg.Private), cfg.Listen, key(cfg.Public), endpoint, pool)
	if cfg.Psk != "" {
		options += "preshared_key=" + key(cfg.Psk) + "\n"
	}
	if d.IpcSet(options) != nil || d.Up() != nil {
		return
	}
	listener, err := stack.ListenTCPAddrPort(netip.AddrPortFrom(ip, port))
	if err != nil {
		return
	}
	defer listener.Close()
	b := bridge{streams: make(map[int]net.Conn), net: stack, local: ip}
	emit(frame{Op: "ready"})
	go monitor(d)
	go func() {
		for id := -1; ; id-- {
			c, e := listener.Accept()
			if e != nil {
				return
			}
			remote, err := netip.ParseAddrPort(c.RemoteAddr().String())
			if err != nil {
				c.Close()
				continue
			}
			b.start(id, remote.Addr().Unmap(), c)
		}
	}()
	for input.Scan() {
		var m frame
		if json.Unmarshal(input.Bytes(), &m) != nil {
			return
		}
		switch m.Op {
		case "dial":
			if m.ID <= 0 {
				return
			}
			ip, _ := netip.ParseAddr(m.IP)
			b.start(m.ID, ip, nil)
		case "play":
			b.mu.Lock()
			c := b.streams[m.ID]
			b.mu.Unlock()
			if c != nil {
				c.SetDeadline(time.Time{})
			}
		case "data":
			b.mu.Lock()
			c := b.streams[m.ID]
			b.mu.Unlock()
			if c != nil {
				c.SetWriteDeadline(time.Now().Add(3 * time.Second))
				if _, e := c.Write(m.Data); e != nil {
					b.drop(m.ID)
				}
			}
		case "end":
			b.drop(m.ID)
		default:
			return
		}
	}
}
