-- kmila_hw: the board's blocks (docs/BLOQUES.md). Written by kmila-board fpga library: do not edit.
-- Each block is a synchronous peripheral on the design's clock (D-HW31): connect clk to the design's clock input.
-- Its pins are chosen in the board map ("blocks"), not here.
library ieee;
use ieee.std_logic_1164.all;

package kmila_hw is

  -- a PWM output on a pin (LEDC): duty/2^RES_BITS of each period at FREQ_HZ
  component kmila_pwm is
    generic (
      FREQ_HZ : integer range 1 to 40000000 := 1000;
      RES_BITS : integer range 1 to 16 := 8);
    port (
      clk : in std_logic;
      duty : in std_logic_vector(RES_BITS - 1 downto 0);
      enable : in std_logic);
  end component;

  -- a hardware UART on two pins: bytes out on tx, bytes in from rx
  component kmila_uart is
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
  end component;

  -- UDP datagrams over the board's Wi-Fi, on LOCAL_PORT
  component kmila_udp is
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
  end component;

  -- ESP-NOW packets to and from other boards, on the Wi-Fi channel the board is on
  component kmila_espnow is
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
  end component;

  -- a BLE peripheral named NAME: what a central writes comes in, notifications go out
  component kmila_ble is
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
  end component;

end package kmila_hw;
