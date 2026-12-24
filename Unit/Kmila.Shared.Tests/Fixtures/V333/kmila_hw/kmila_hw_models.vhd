-- kmila_hw_models: the board's blocks for a simulator (Kmila, GHDL), with the components of kmila_hw.vhd. Each model is
-- the block's edge logic (core/src/kvfpga_blocks.cpp, D-HW31: it samples its inputs just before the rising edge and
-- changes its outputs with it) and the PC's loop transport (kmila-board fpga sim --block NAME=loop): what the block
-- sends comes back to it, a packet at a time; every send is confirmed at once, and the link is up from the first edge.
-- So GHDL with these models and the virtual FPGA with loop transports give the same cycles (conformance/kvfpga/blocks,
-- the oracle's cosimulation). What the design sends is also reported.
-- Not for synthesis: on the board the blocks are its peripherals, black boxes to the netlist (kmila_hw.v).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity kmila_pwm is
  generic (
    FREQ_HZ : integer range 1 to 40000000 := 1000;
    RES_BITS : integer range 1 to 16 := 8);
  port (
    clk : in std_logic;
    duty : in std_logic_vector(RES_BITS - 1 downto 0);
    enable : in std_logic);
end entity;

architecture loopback of kmila_pwm is
begin
  -- The PWM has no outputs into the design: the model says what the pin would do whenever duty or enable changes.
  process (clk)
    variable known : boolean := false;
    variable last_duty : std_logic_vector(RES_BITS - 1 downto 0);
    variable last_enable : std_logic;
  begin
    if rising_edge(clk) then
      if not known or duty /= last_duty or enable /= last_enable then
        if enable = '1' then
          report "kmila_pwm: on, " & integer'image(to_integer(unsigned(duty))) & "/" & integer'image(2 ** RES_BITS) &
                 " of each period at " & integer'image(FREQ_HZ) & " Hz";
        else
          report "kmila_pwm: off";
        end if;
        known := true;
        last_duty := duty;
        last_enable := enable;
      end if;
    end if;
  end process;
end architecture;

-- The blocks with a byte stream share one edge logic: kmila_packet_loop, bytes with `last` and a queue of packets (a
-- UART's are one byte each).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity kmila_packet_loop is
  generic (
    KIND : string;          -- the block's type, for the reports
    MAX_PACKET : positive); -- the longest packet it carries; a longer one is dropped whole
  port (
    clk : in std_logic;
    tx_data : in std_logic_vector(7 downto 0);
    tx_last : in std_logic;
    tx_valid : in std_logic;
    tx_done : out std_logic;
    tx_ok : out std_logic;
    rx_data : out std_logic_vector(7 downto 0);
    rx_last : out std_logic;
    rx_valid : out std_logic;
    rx_ready : in std_logic;
    link : out std_logic);
end entity;

architecture loopback of kmila_packet_loop is
  signal shown_data : std_logic_vector(7 downto 0) := x"00";
  signal shown_last, shown_valid, done, ok, up : std_logic := '0';
begin
  process (clk)
    constant DEPTH : natural := 16384;  -- bytes waiting, in all the packets the design has not read yet
    type byte_array is array (0 to DEPTH - 1) of std_logic_vector(7 downto 0);
    type length_array is array (0 to DEPTH - 1) of natural;  -- as many packets as bytes: a UART's are one byte each
    variable queue : byte_array;
    variable lengths : length_array;
    variable byte_head, byte_count, packet_head, packet_count : natural := 0;
    -- the packet the design is writing: its bytes go to the queue after the waiting ones, counted when it ends
    variable building_len : natural := 0;
    variable too_long : boolean := false;
    -- the packet shown to the design: its first byte in the queue, its length, the byte shown now
    variable rx_start, rx_len, rx_at : natural := 0;
    variable sent, dropped : boolean;
  begin
    if rising_edge(clk) then
      sent := false;
      dropped := false;
      -- The design → block stream (tx_ready is always 1): bytes up to `last` make a packet.
      if tx_valid = '1' then
        if building_len < MAX_PACKET then
          assert byte_count + building_len < DEPTH and packet_count < DEPTH
            report KIND & ": " & integer'image(packet_count) & " packets (" & integer'image(byte_count) &
                   " bytes) are waiting for the design to read them (rx_ready); the model holds no more"
            severity failure;
          queue((byte_head + byte_count + building_len) mod DEPTH) := tx_data;
          building_len := building_len + 1;
        else
          too_long := true;
        end if;
        if tx_last = '1' then
          if too_long then
            report KIND & ": a packet longer than " & integer'image(MAX_PACKET) & " bytes was dropped whole";
            dropped := true;
          else
            report KIND & ": sent a packet of " & integer'image(building_len) & " bytes, the first 0x" &
                   to_hstring(queue((byte_head + byte_count) mod DEPTH));
            lengths((packet_head + packet_count) mod DEPTH) := building_len;
            byte_count := byte_count + building_len;
            packet_count := packet_count + 1;
            sent := true;
          end if;
          building_len := 0;
          too_long := false;
        end if;
      end if;
      -- The loop confirms a send at once; a dropped packet is done and not ok.
      done <= '1' when sent or dropped else '0';
      ok <= '1' when sent else '0';
      up <= '1';
      -- The block → design stream: the byte shown passes when rx_valid and rx_ready are 1.
      if rx_len > 0 and rx_ready = '1' then
        rx_at := rx_at + 1;
        if rx_at >= rx_len then
          byte_head := (byte_head + rx_len) mod DEPTH;
          byte_count := byte_count - rx_len;
          rx_len := 0;
          rx_at := 0;
        end if;
      end if;
      if rx_len = 0 and packet_count > 0 then
        rx_start := byte_head;
        rx_len := lengths(packet_head);
        rx_at := 0;
        packet_head := (packet_head + 1) mod DEPTH;
        packet_count := packet_count - 1;
      end if;
      shown_valid <= '1' when rx_len > 0 else '0';
      shown_data <= queue((rx_start + rx_at) mod DEPTH) when rx_len > 0 else x"00";
      shown_last <= '1' when rx_len > 0 and rx_at + 1 = rx_len else '0';
    end if;
  end process;
  tx_done <= done;
  tx_ok <= ok;
  rx_data <= shown_data;
  rx_last <= shown_last;
  rx_valid <= shown_valid;
  link <= up;
end architecture;

library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity kmila_uart is
  generic (
    BAUD : integer range 300 to 5000000 := 115200);
  port (
    clk : in std_logic;
    tx_data : in std_logic_vector(7 downto 0);
    tx_valid : in std_logic;
    tx_ready : out std_logic;
    rx_data : out std_logic_vector(7 downto 0);
    rx_valid : out std_logic;
    rx_ready : in std_logic;
    rx_overrun : out std_logic);
end entity;

architecture loopback of kmila_uart is
begin
  -- A byte is a one-byte packet: what the design sends comes back to its own input, as a UART on one pad (tx_ready
  -- is always 1, and nothing is ever lost: rx_overrun stays 0).
  stream : entity work.kmila_packet_loop
    generic map (KIND => "kmila_uart", MAX_PACKET => 1)
    port map (clk => clk, tx_data => tx_data, tx_last => '1', tx_valid => tx_valid, tx_done => open, tx_ok => open,
              rx_data => rx_data, rx_last => open, rx_valid => rx_valid, rx_ready => rx_ready, link => open);
  tx_ready <= '1';
  rx_overrun <= '0';
end architecture;

library ieee;
use ieee.std_logic_1164.all;

entity kmila_udp is
  generic (
    LOCAL_PORT : integer range 1 to 65535 := 4210;
    REMOTE_PORT : integer range 0 to 65535 := 0);
  port (
    clk : in std_logic;
    tx_data : in std_logic_vector(7 downto 0);
    tx_last : in std_logic;
    tx_valid : in std_logic;
    tx_ready : out std_logic;
    rx_data : out std_logic_vector(7 downto 0);
    rx_last : out std_logic;
    rx_valid : out std_logic;
    rx_ready : in std_logic;
    link_up : out std_logic);
end entity;

architecture loopback of kmila_udp is
begin
  stream : entity work.kmila_packet_loop
    generic map (KIND => "kmila_udp", MAX_PACKET => 512)
    port map (clk => clk, tx_data => tx_data, tx_last => tx_last, tx_valid => tx_valid, tx_done => open, tx_ok => open,
              rx_data => rx_data, rx_last => rx_last, rx_valid => rx_valid, rx_ready => rx_ready, link => link_up);
  tx_ready <= '1';
end architecture;

library ieee;
use ieee.std_logic_1164.all;

entity kmila_espnow is
  port (
    clk : in std_logic;
    tx_dest : in std_logic_vector(47 downto 0);
    tx_data : in std_logic_vector(7 downto 0);
    tx_last : in std_logic;
    tx_valid : in std_logic;
    tx_ready : out std_logic;
    tx_done : out std_logic;
    tx_ok : out std_logic;
    rx_src : out std_logic_vector(47 downto 0);
    rx_data : out std_logic_vector(7 downto 0);
    rx_last : out std_logic;
    rx_valid : out std_logic;
    rx_ready : in std_logic);
end entity;

architecture loopback of kmila_espnow is
begin
  -- The loop hears every packet the block sends, whatever tx_dest says, with no sender (rx_src 0).
  stream : entity work.kmila_packet_loop
    generic map (KIND => "kmila_espnow", MAX_PACKET => 250)
    port map (clk => clk, tx_data => tx_data, tx_last => tx_last, tx_valid => tx_valid, tx_done => tx_done, tx_ok => tx_ok,
              rx_data => rx_data, rx_last => rx_last, rx_valid => rx_valid, rx_ready => rx_ready, link => open);
  tx_ready <= '1';
  rx_src <= (others => '0');
end architecture;

library ieee;
use ieee.std_logic_1164.all;

entity kmila_ble is
  generic (
    NAME : string := "kmila");
  port (
    clk : in std_logic;
    connected : out std_logic;
    rx_data : out std_logic_vector(7 downto 0);
    rx_last : out std_logic;
    rx_valid : out std_logic;
    rx_ready : in std_logic;
    tx_data : in std_logic_vector(7 downto 0);
    tx_last : in std_logic;
    tx_valid : in std_logic;
    tx_ready : out std_logic);
end entity;

architecture loopback of kmila_ble is
begin
  -- A central that writes back each notification: connected from the first edge.
  stream : entity work.kmila_packet_loop
    generic map (KIND => "kmila_ble " & NAME, MAX_PACKET => 244)
    port map (clk => clk, tx_data => tx_data, tx_last => tx_last, tx_valid => tx_valid, tx_done => open, tx_ok => open,
              rx_data => rx_data, rx_last => rx_last, rx_valid => rx_valid, rx_ready => rx_ready, link => connected);
  tx_ready <= '1';
end architecture;
