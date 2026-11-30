-- S2: the clk'event and clk = '1' idiom is a rising edge: a 4-bit register.
library ieee;
use ieee.std_logic_1164.all;

entity s2_event is
  port (clk : in std_logic; d : in std_logic_vector(3 downto 0); q : out std_logic_vector(3 downto 0));
end entity;

architecture rtl of s2_event is
begin
  process (clk)
  begin
    if clk'event and clk = '1' then
      q <= d;
    end if;
  end process;
end architecture;
