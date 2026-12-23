library ieee;
use ieee.std_logic_1164.all;
entity chain_inv is
  port (i : in std_logic; o : out std_logic);
end entity;
architecture rtl of chain_inv is
begin
  o <= not i;
end architecture;
