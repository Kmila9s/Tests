-- v3.3.2 F: an array-of-vectors output (a small register file) written at the selected address.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.harness_types_pkg.all;
entity harness_arr is
  port (clk : in std_logic; sel : in unsigned(1 downto 0); d : in std_logic_vector(7 downto 0); mem : out word_array);
end entity;
architecture rtl of harness_arr is
  signal r : word_array := (others => (others => '0'));
begin
  process (clk)
  begin
    if rising_edge(clk) then
      r(to_integer(sel)) <= d;
    end if;
  end process;
  mem <= r;
end architecture;
