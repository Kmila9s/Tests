-- HW-E6: a UART that hears itself. tx and rx share one pin in the map (its loopback): the design sends 0, 1, 2, ...
-- (1000 bytes), and counts each byte it receives as good when it is the one after the last, bad otherwise.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.kmila_hw.all;

entity uart_probe is
  generic (BAUD : integer := 115200);
  port (clk : in std_logic;
        sent, good, bad : out std_logic_vector(15 downto 0));
end entity;

architecture rtl of uart_probe is
  signal tx_data, rx_data : std_logic_vector(7 downto 0);
  signal tx_valid, tx_ready, rx_valid : std_logic;
  signal next_byte, expect : unsigned(7 downto 0) := (others => '0');
  signal n_sent, n_good, n_bad : unsigned(15 downto 0) := (others => '0');
begin
  u_uart : kmila_uart
    generic map (BAUD => BAUD)
    port map (clk => clk, tx_data => tx_data, tx_valid => tx_valid, tx_ready => tx_ready,
              rx_data => rx_data, rx_valid => rx_valid, rx_ready => '1', rx_overrun => open);
  tx_data <= std_logic_vector(next_byte);
  tx_valid <= '1' when n_sent < 1000 else '0';

  process (clk)
  begin
    if rising_edge(clk) then
      if tx_valid = '1' and tx_ready = '1' then
        next_byte <= next_byte + 1;
        n_sent <= n_sent + 1;
      end if;
      if rx_valid = '1' then
        if unsigned(rx_data) = expect then
          n_good <= n_good + 1;
        else
          n_bad <= n_bad + 1;
        end if;
        expect <= unsigned(rx_data) + 1;
      end if;
    end if;
  end process;

  sent <= std_logic_vector(n_sent);
  good <= std_logic_vector(n_good);
  bad <= std_logic_vector(n_bad);
end architecture;
