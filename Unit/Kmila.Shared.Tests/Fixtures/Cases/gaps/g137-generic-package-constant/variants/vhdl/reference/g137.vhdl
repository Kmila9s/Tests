-- G137: a generic whose default is a package constant (test20: CLK_FREQ := SYS_CLK_FREQ).
library ieee;
use ieee.std_logic_1164.all;

package p137 is
  constant SYS_CLK : integer := 1000;
  constant BAUD    : integer := 10;
end package;

library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.p137.all;

entity g137 is
  generic (CLK_FREQ : integer := SYS_CLK; BAUD_RATE : integer := BAUD);
end entity;

architecture rtl of g137 is
  constant DIVISOR : integer := CLK_FREQ / BAUD_RATE;
  signal d : unsigned(7 downto 0) := to_unsigned(DIVISOR, 8);
  signal f : integer := CLK_FREQ;
begin
end architecture;
