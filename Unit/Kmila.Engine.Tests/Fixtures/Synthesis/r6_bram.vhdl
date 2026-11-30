-- R6: an array type that is declared but not used is no block RAM; a used 1024 x 18
-- memory is one 18 Kb block.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity r6_unused_type is
  port (a : in std_logic; y : out std_logic);
end entity;

architecture rtl of r6_unused_type is
  type big_t is array (0 to 4095) of std_logic_vector(31 downto 0);
begin
  y <= not a;
end architecture;

library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity r6_ram is
  port (clk, we : in std_logic;
        addr : in std_logic_vector(9 downto 0);
        din  : in std_logic_vector(17 downto 0);
        dout : out std_logic_vector(17 downto 0));
end entity;

architecture rtl of r6_ram is
  type mem_t is array (0 to 1023) of std_logic_vector(17 downto 0);
  signal mem : mem_t;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if we = '1' then
        mem(to_integer(unsigned(addr))) <= din;
      end if;
      dout <= mem(to_integer(unsigned(addr)));
    end if;
  end process;
end architecture;
