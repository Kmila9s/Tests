-- R3: a registered comparison (`lt <= a < b`) is one flip-flop; the comparison does not
-- turn the target into an output port.
library ieee;
use ieee.std_logic_1164.all;

entity r3_comparison is
  port (clk : in std_logic; a, b : in std_logic_vector(3 downto 0); y : out std_logic);
end entity;

architecture rtl of r3_comparison is
  signal lt : boolean := false;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      lt <= a < b;
    end if;
  end process;
  y <= '1' when lt else '0';
end architecture;
